using System.ComponentModel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Shiny;
using Shiny.Infrastructure;
using MauiShell = Microsoft.Maui.Controls.Shell;

namespace Shiny.MauiDevFlow.Tests;

/// <summary>Runs main thread work inline; the tests have no UI thread.</summary>
sealed class InlineMainThread : IMainThread
{
    public int Calls;

    public Task InvokeOnMainThreadAsync(Action action)
    {
        Calls++;
        action();
        return Task.CompletedTask;
    }

    public Task InvokeOnMainThreadAsync(Func<Task> func)
    {
        Calls++;
        return func();
    }

    public Task<T> InvokeOnMainThreadAsync<T>(Func<Task<T>> func)
    {
        Calls++;
        return func();
    }

    public void BeginInvokeOnMainThread(Action action)
    {
        Calls++;
        action();
    }
}

/// <summary>
/// Stands in for Shiny's navigator, which needs a running Shell. It runs Shiny's real interceptor pipeline
/// and raises the navigator's events the way <c>ShinyShellNavigator</c> does when Shell moves.
/// </summary>
sealed class FakeNavigator(IServiceProvider services) : INavigator
{
    public string Location { get; private set; } = "//home";
    public List<(string Uri, IReadOnlyDictionary<string, object> Args)> Navigations { get; } = [];

    public event EventHandler<NavigationEventArgs>? Navigating;
    public event EventHandler<NavigatedEventArgs>? Navigated;

    public INavigationBuilder CreateBuilder(bool fromRoot = false) => throw new NotSupportedException();

    public Task<bool> NavigateTo(string route, bool relativeNavigation = true, bool bypassInterceptors = false, CancellationToken cancellationToken = default, params IEnumerable<(string Key, object Value)> args)
        => Go(relativeNavigation ? route : $"//{route}", relativeNavigation ? NavigationType.Push : NavigationType.SetRoot, args, bypassInterceptors);

    public Task<bool> NavigateTo<TViewModel>(Action<TViewModel>? configure = null, bool relativeNavigation = true, bool bypassInterceptors = false, CancellationToken cancellationToken = default, params IEnumerable<(string Key, object Value)> args)
        => Go(typeof(TViewModel).Name, NavigationType.Push, args, bypassInterceptors);

    public Task<DialogResult<T>> ShowDialog<TViewModel, T>(Action<TViewModel>? configure = null, CancellationToken cancellationToken = default) where TViewModel : class, IDialogAware<T>
        => Task.FromResult(DialogResult<T>.Cancel());

    public Task<bool> PopToRoot(params IEnumerable<(string Key, object Value)> args) => Go("..", NavigationType.PopToRoot, args, false);
    public Task<bool> PopToRoot(bool bypassInterceptors, CancellationToken cancellationToken = default, params IEnumerable<(string Key, object Value)> args) => Go("..", NavigationType.PopToRoot, args, bypassInterceptors);
    public Task<bool> GoBack(params IEnumerable<(string Key, object Value)> args) => Go("..", NavigationType.GoBack, args, false);
    public Task<bool> GoBack(int backCount = 1, params IEnumerable<(string Key, object Value)> args) => Go(string.Join("/", Enumerable.Repeat("..", backCount)), NavigationType.GoBack, args, false);
    public Task<bool> GoBack(int backCount, bool bypassInterceptors, CancellationToken cancellationToken = default, params IEnumerable<(string Key, object Value)> args) => Go(string.Join("/", Enumerable.Repeat("..", backCount)), NavigationType.GoBack, args, bypassInterceptors);
    public Task SwitchShell(MauiShell shell) => Task.CompletedTask;
    public Task SwitchShell<TShell>() where TShell : MauiShell => Task.CompletedTask;
    public Task SetTabBadge(string route, int value) => Task.CompletedTask;
    public Task SetTabBadge<TViewModel>(int value) => Task.CompletedTask;
    public Task ClearTabBadge(string route) => Task.CompletedTask;
    public Task ClearTabBadge<TViewModel>() => Task.CompletedTask;

    async Task<bool> Go(string uri, NavigationType type, IEnumerable<(string Key, object Value)> args, bool bypass)
    {
        var parameters = args.ToDictionary(a => a.Key, a => a.Value);
        object? viewModel = null;
        if (!bypass)
        {
            var interception = await services.GetRequiredService<NavigationInterceptorPipeline>()
                .Run(uri, type, parameters, resolveViewModel: true);
            if (interception.IsCancelled)
                return false;
            viewModel = interception.ViewModel;
            if (interception.IsRedirected)
            {
                uri = interception.Uri;
                type = NavigationUri.GetNavigationType(uri);
            }
        }

        if (uri.Contains("missing", StringComparison.Ordinal))
            throw new ArgumentException($"unable to figure out route for: {uri}");

        Navigating?.Invoke(this, new NavigationEventArgs(Location, null, uri, type, parameters));
        Navigations.Add((uri, parameters));
        Location = uri;
        Navigated?.Invoke(this, new NavigatedEventArgs(uri, viewModel, type, parameters));
        return true;
    }
}

/// <summary>Records what the app's dialogs would have shown, answering from a script.</summary>
sealed class FakeDialogs : IDialogs
{
    public List<string> Shown { get; } = [];
    public bool ConfirmAnswer { get; set; } = true;

    public Task Alert(string? title, string message, string acceptText = "OK")
    {
        Shown.Add($"alert:{message}");
        return Task.CompletedTask;
    }

    public Task<bool> Confirm(string? title, string message, string acceptText = "Yes", string cancelText = "No")
    {
        Shown.Add($"confirm:{message}");
        return Task.FromResult(ConfirmAnswer);
    }

    public Task<string?> Prompt(string? title, string message, string acceptText = "OK", string cancelText = "Cancel", string? placeholder = null, string initialValue = "", int maxLength = -1, Keyboard? keyboard = null)
    {
        Shown.Add($"prompt:{message}");
        return Task.FromResult<string?>("typed");
    }

    public Task<string> ActionSheet(string? title, string? cancel, string? destruction, params string[] buttons)
    {
        Shown.Add($"sheet:{title}");
        return Task.FromResult(buttons[0]);
    }
}

/// <summary>An app interceptor: sends <c>secret</c> to the login page and refuses <c>blocked</c>.</summary>
sealed class GuardInterceptor : INavigationInterceptor
{
    public List<string> Seen { get; } = [];

    public Task<NavigationInterceptorResult> InterceptNavigationAsync(string uri, object? viewModel, CancellationToken cancellationToken)
    {
        Seen.Add(uri);
        if (uri.Contains("blocked", StringComparison.Ordinal))
            return Task.FromResult(NavigationInterceptorResult.Cancel());
        if (uri.Contains("secret", StringComparison.Ordinal))
            return Task.FromResult(NavigationInterceptorResult.Redirect("//login"));
        return Task.FromResult(NavigationInterceptorResult.Continue);
    }
}

public sealed class HomePage : ContentPage;
public sealed class DetailsPage : ContentPage;
public sealed class LoginPage : ContentPage;

public sealed class HomeViewModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public string Greeting { get; set; } = "Hello";
    public int Count { get; set; } = 3;
    public List<string> Items { get; } = ["a", "b"];
    public string Broken => throw new InvalidOperationException("not loaded");
    public System.Windows.Input.ICommand Refresh { get; } = new Command(() => { });
    internal void Raise() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
}

public sealed class DetailsViewModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public int ProductId { get; set; }
    internal void Raise() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
}

public sealed class LoginViewModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    internal void Raise() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
}
