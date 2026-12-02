using Microsoft.Maui.Controls;
using Shiny.MauiDevFlow;
using MauiShell = Microsoft.Maui.Controls.Shell;

namespace Shiny.Maui.Shell.MauiDevFlow;

/// <summary>
/// Wraps the app's <see cref="INavigator"/> so the plugin records every call and how it ended, and hears
/// its <see cref="INavigator.Navigating"/> and <see cref="INavigator.Navigated"/> events from the moment
/// the navigator is created. Everything passes straight through.
/// </summary>
/// <remarks>
/// <see cref="INavigator"/> has no optional interfaces in Shiny.Maui.Shell, so the wrapper hides nothing.
/// Code that resolves <c>ShinyShellNavigator</c> directly (Shiny's own app link and shortcut routers do)
/// bypasses it; those navigations still reach the feed through the events and the interceptor.
/// </remarks>
public sealed class DevFlowNavigator : INavigator
{
    readonly ShellDevFlowRecorder recorder;

    internal DevFlowNavigator(INavigator inner, ShellDevFlowRecorder recorder)
    {
        Inner = inner;
        this.recorder = recorder;
        inner.Navigating += (_, args) => recorder.Navigating(args);
        inner.Navigated += (_, args) => recorder.Navigated(args);
    }

    /// <summary>The app's navigator.</summary>
    public INavigator Inner { get; }

    /// <inheritdoc />
    public event EventHandler<NavigationEventArgs>? Navigating
    {
        add => Inner.Navigating += value;
        remove => Inner.Navigating -= value;
    }

    /// <inheritdoc />
    public event EventHandler<NavigatedEventArgs>? Navigated
    {
        add => Inner.Navigated += value;
        remove => Inner.Navigated -= value;
    }

    /// <inheritdoc />
    public INavigationBuilder CreateBuilder(bool fromRoot = false)
        => new DevFlowNavigationBuilder(Inner.CreateBuilder(fromRoot), recorder, fromRoot);

    /// <inheritdoc />
    public Task<bool> NavigateTo(
        string route,
        bool relativeNavigation = true,
        bool bypassInterceptors = false,
        CancellationToken cancellationToken = default,
        params IEnumerable<(string Key, object Value)> args)
    {
        var list = args.ToList();
        return Navigation(
            nameof(NavigateTo),
            relativeNavigation ? route : $"//{route}",
            list,
            () => Inner.NavigateTo(route, relativeNavigation, bypassInterceptors, cancellationToken, list));
    }

    /// <inheritdoc />
    public Task<bool> NavigateTo<TViewModel>(
        Action<TViewModel>? configure = null,
        bool relativeNavigation = true,
        bool bypassInterceptors = false,
        CancellationToken cancellationToken = default,
        params IEnumerable<(string Key, object Value)> args)
    {
        var list = args.ToList();
        return Navigation(
            $"NavigateTo<{Describe.TypeName(typeof(TViewModel))}>",
            null,
            list,
            () => Inner.NavigateTo(configure, relativeNavigation, bypassInterceptors, cancellationToken, list));
    }

    /// <inheritdoc />
    public Task<DialogResult<T>> ShowDialog<TViewModel, T>(Action<TViewModel>? configure = null, CancellationToken cancellationToken = default)
        where TViewModel : class, IDialogAware<T>
        => recorder.Track(
            $"ShowDialog<{Describe.TypeName(typeof(TViewModel))}>",
            null,
            null,
            () => Inner.ShowDialog<TViewModel, T>(configure, cancellationToken),
            result => result.IsCancelled ? "cancelled" : "ok");

    /// <inheritdoc />
    public Task<bool> PopToRoot(params IEnumerable<(string Key, object Value)> args)
    {
        var list = args.ToList();
        return Navigation(nameof(PopToRoot), null, list, () => Inner.PopToRoot(list));
    }

    /// <inheritdoc />
    public Task<bool> PopToRoot(bool bypassInterceptors, CancellationToken cancellationToken = default, params IEnumerable<(string Key, object Value)> args)
    {
        var list = args.ToList();
        return Navigation(nameof(PopToRoot), null, list, () => Inner.PopToRoot(bypassInterceptors, cancellationToken, list));
    }

    /// <inheritdoc />
    public Task<bool> GoBack(params IEnumerable<(string Key, object Value)> args)
    {
        var list = args.ToList();
        return Navigation(nameof(GoBack), "..", list, () => Inner.GoBack(list));
    }

    /// <inheritdoc />
    public Task<bool> GoBack(int backCount = 1, params IEnumerable<(string Key, object Value)> args)
    {
        var list = args.ToList();
        return Navigation(nameof(GoBack), BackUri(backCount), list, () => Inner.GoBack(backCount, list));
    }

    /// <inheritdoc />
    public Task<bool> GoBack(int backCount, bool bypassInterceptors, CancellationToken cancellationToken = default, params IEnumerable<(string Key, object Value)> args)
    {
        var list = args.ToList();
        return Navigation(nameof(GoBack), BackUri(backCount), list, () => Inner.GoBack(backCount, bypassInterceptors, cancellationToken, list));
    }

    /// <inheritdoc />
    public Task SwitchShell(MauiShell shell)
        => Unit(nameof(SwitchShell), shell.GetType().Name, () => Inner.SwitchShell(shell));

    /// <inheritdoc />
    public Task SwitchShell<TShell>() where TShell : MauiShell
        => Unit(nameof(SwitchShell), typeof(TShell).Name, () => Inner.SwitchShell<TShell>());

    /// <inheritdoc />
    public Task SetTabBadge(string route, int value)
        => Unit(nameof(SetTabBadge), route, () => Inner.SetTabBadge(route, value), value);

    /// <inheritdoc />
    public Task SetTabBadge<TViewModel>(int value)
        => Unit(nameof(SetTabBadge), Describe.TypeName(typeof(TViewModel)), () => Inner.SetTabBadge<TViewModel>(value), value);

    /// <inheritdoc />
    public Task ClearTabBadge(string route)
        => Unit(nameof(ClearTabBadge), route, () => Inner.ClearTabBadge(route));

    /// <inheritdoc />
    public Task ClearTabBadge<TViewModel>()
        => Unit(nameof(ClearTabBadge), Describe.TypeName(typeof(TViewModel)), () => Inner.ClearTabBadge<TViewModel>());

    Task<bool> Navigation(string method, string? route, IEnumerable<(string Key, object Value)> args, Func<Task<bool>> call)
        => recorder.Track(method, route, args, call, navigated => navigated ? "ok" : "cancelled");

    Task Unit(string method, string? route, Func<Task> call, int? badge = null)
        => recorder.Track(
            method,
            route,
            badge is { } value ? [("value", (object)value)] : null,
            async () =>
            {
                await call().ConfigureAwait(false);
                return true;
            },
            _ => "ok");

    static string BackUri(int count) => string.Join("/", Enumerable.Repeat("..", Math.Max(1, count)));
}

/// <summary>Records the navigation a fluent <see cref="INavigationBuilder"/> chain ends in.</summary>
sealed class DevFlowNavigationBuilder(INavigationBuilder inner, ShellDevFlowRecorder recorder, bool fromRoot) : INavigationBuilder
{
    readonly List<string> segments = [];

    public INavigationBuilder PopBack(int count = 1)
    {
        inner.PopBack(count);
        segments.AddRange(Enumerable.Repeat("..", count));
        return this;
    }

    public INavigationBuilder Add<TViewModel>() where TViewModel : class
    {
        inner.Add<TViewModel>();
        segments.Add(Describe.TypeName(typeof(TViewModel)));
        return this;
    }

    public INavigationBuilder Add<TViewModel>(Action<TViewModel> configure) where TViewModel : class
    {
        inner.Add(configure);
        segments.Add(Describe.TypeName(typeof(TViewModel)));
        return this;
    }

    public INavigationBuilder Add(string routeName)
    {
        inner.Add(routeName);
        segments.Add(routeName);
        return this;
    }

    public INavigationBuilder BypassInterceptors()
    {
        inner.BypassInterceptors();
        return this;
    }

    public Task<bool> Navigate(bool bypassInterceptors = false, CancellationToken cancellationToken = default)
        => recorder.Track(
            "Builder.Navigate",
            (fromRoot ? "//" : string.Empty) + string.Join("/", segments),
            null,
            () => inner.Navigate(bypassInterceptors, cancellationToken),
            navigated => navigated ? "ok" : "cancelled");
}
