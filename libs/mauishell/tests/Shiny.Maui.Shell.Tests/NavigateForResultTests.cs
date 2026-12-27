using System.ComponentModel;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Shiny.Infrastructure;
using Shouldly;

namespace Shiny.Maui.Shell.Tests;


/// <summary>
/// <see cref="INavigator.NavigateForResult{TViewModel, T}"/> paths that finish before Shell is
/// touched. A completed result needs a live Shell to push and pop the page, so that path is covered
/// by the Sample's UI tests rather than here.
/// </summary>
public class NavigateForResultTests
{
    class PickPage : ContentPage { }
    class ItemPage : ContentPage { }

    class PickViewModel : INotifyPropertyChanged, IDialogAware<string>
    {
#pragma warning disable CS0067
        public event PropertyChangedEventHandler? PropertyChanged;
#pragma warning restore CS0067
        public event EventHandler<string>? Completed;
        public event EventHandler? Cancelled;

        public bool HasSubscribers => this.Completed != null || this.Cancelled != null;
        public void Pick(string value) => this.Completed?.Invoke(this, value);
        public void Cancel() => this.Cancelled?.Invoke(this, EventArgs.Empty);
    }

    class ItemViewModel : PickViewModel { }

    class DelegateInterceptor(Func<string, object?, NavigationInterceptorResult> handler) : INavigationInterceptor
    {
        public Task<NavigationInterceptorResult> InterceptNavigationAsync(string uri, object? viewModel, CancellationToken cancellationToken)
            => Task.FromResult(handler(uri, viewModel));
    }


    static (ShinyShellNavigator Navigator, IServiceProvider Services) Build(params INavigationInterceptor[] interceptors)
    {
        var appBuilder = new ShinyAppBuilder(MauiApp.CreateBuilder(false));
        appBuilder.Add<PickPage, PickViewModel>("pick");
        appBuilder.Add<ItemPage, ItemViewModel>("item", registerRoute: false);

        var services = new ServiceCollection();
        services.AddTransient<PickViewModel>();
        services.AddTransient<ItemViewModel>();
        services.AddSingleton<IApplication>(new Application());
        foreach (var interceptor in interceptors)
            services.AddSingleton(interceptor);
        var sp = services.BuildServiceProvider();

        var navigator = new ShinyShellNavigator(
            NullLogger<ShinyShellNavigator>.Instance,
            appBuilder,
            new ShellTabBadgeManager(),
            new ShellNavigationConfigurator(),
            new NavigationInterceptorPipeline(
                NullLogger<NavigationInterceptorPipeline>.Instance,
                sp,
                appBuilder,
                new NavigationContextAccessor()
            ),
            new NavigationObservers(NullLogger<NavigationObservers>.Instance, sp),
            new DialogObservers(NullLogger<DialogObservers>.Instance, sp),
            new PageInitializer(NullLogger<PageInitializer>.Instance)
        );
        navigator.Initialize(sp);
        return (navigator, sp);
    }


    [Fact]
    public async Task InterceptorCancels_ResultIsCancelled_AndEventsAreReleased()
    {
        PickViewModel? seen = null;
        var (navigator, _) = Build(new DelegateInterceptor((_, vm) =>
        {
            seen = vm as PickViewModel;
            return NavigationInterceptorResult.Cancel();
        }));

        var result = await navigator.NavigateForResult<PickViewModel, string>();

        result.IsCancelled.ShouldBeTrue();
        seen.ShouldNotBeNull();
        seen.HasSubscribers.ShouldBeFalse("the navigator must unsubscribe once the call is over");
    }


    [Fact]
    public async Task Configure_RunsBeforeTheInterceptorsSeeTheViewModel()
    {
        string? tagSeen = null;
        var (navigator, _) = Build(new DelegateInterceptor((_, vm) =>
        {
            tagSeen = (vm as PickViewModel)?.GetHashCode().ToString();
            return NavigationInterceptorResult.Cancel();
        }));

        PickViewModel? configured = null;
        await navigator.NavigateForResult<PickViewModel, string>(x => configured = x);

        configured.ShouldNotBeNull();
        tagSeen.ShouldBe(configured.GetHashCode().ToString());
    }


    [Fact]
    public async Task CompletedDuringConfigure_ReturnsThatResult_WithoutBeingOverwrittenByTheRefusal()
    {
        var (navigator, _) = Build(new DelegateInterceptor((_, _) => NavigationInterceptorResult.Cancel()));

        var result = await navigator.NavigateForResult<PickViewModel, string>(x => x.Pick("red"));

        // The first finish wins: the ViewModel answered before the push was refused.
        result.IsCancelled.ShouldBeFalse();
        result.Value.ShouldBe("red");
    }


    [Fact]
    public async Task ShellContentRoute_Throws()
    {
        var (navigator, _) = Build();

        var ex = await Should.ThrowAsync<InvalidOperationException>(
            () => navigator.NavigateForResult<ItemViewModel, string>()
        );
        ex.Message.ShouldContain("registerRoute: false");
    }


    [Fact]
    public async Task UnmappedViewModel_Throws()
    {
        var (navigator, _) = Build();

        await Should.ThrowAsync<InvalidOperationException>(
            () => navigator.NavigateForResult<UnmappedViewModel, string>()
        );
    }


    [Fact]
    public async Task AlreadyCancelledToken_Throws()
    {
        var (navigator, _) = Build();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Should.ThrowAsync<OperationCanceledException>(
            () => navigator.NavigateForResult<PickViewModel, string>(cancellationToken: cts.Token)
        );
    }


    [Fact]
    public async Task CompletedDuringConfigure_IsNeverPushed()
    {
        // Pushing it anyway would leave a page nobody is waiting on, with its events unsubscribed.
        var asked = 0;
        var (navigator, _) = Build(new DelegateInterceptor((_, _) =>
        {
            asked++;
            return NavigationInterceptorResult.Continue;
        }));

        var result = await navigator.NavigateForResult<PickViewModel, string>(x => x.Pick("red"));

        result.Value.ShouldBe("red");
        asked.ShouldBe(0, "the navigation must not even be attempted");
    }


    [Fact]
    public async Task CallerCancelsDuringConfigure_IsNeverPushed()
    {
        var asked = 0;
        var (navigator, _) = Build(new DelegateInterceptor((_, _) =>
        {
            asked++;
            return NavigationInterceptorResult.Continue;
        }));
        using var cts = new CancellationTokenSource();

        await Should.ThrowAsync<OperationCanceledException>(
            () => navigator.NavigateForResult<PickViewModel, string>(_ => cts.Cancel(), cancellationToken: cts.Token)
        );
        asked.ShouldBe(0);
    }


    [Fact]
    public async Task CallerCancelsWhileAnInterceptorDecides_ThrowsAndReleasesTheViewModel()
    {
        using var cts = new CancellationTokenSource();
        PickViewModel? seen = null;
        var (navigator, _) = Build(new DelegateInterceptor((_, vm) =>
        {
            seen = vm as PickViewModel;
            cts.Cancel();   // eg. the user closed the screen that asked
            return NavigationInterceptorResult.Cancel();
        }));

        await Should.ThrowAsync<OperationCanceledException>(
            () => navigator.NavigateForResult<PickViewModel, string>(cancellationToken: cts.Token)
        );
        seen!.HasSubscribers.ShouldBeFalse();
    }


    // --- which pages a finished result page takes with it ------------------------------------------

    class FakeNavigation(IReadOnlyList<Page> stack, IReadOnlyList<Page> modals) : INavigation
    {
        public IReadOnlyList<Page> NavigationStack => stack;
        public IReadOnlyList<Page> ModalStack => modals;
        public void InsertPageBefore(Page page, Page before) => throw new NotSupportedException();
        public Task<Page> PopAsync() => throw new NotSupportedException();
        public Task<Page> PopAsync(bool animated) => throw new NotSupportedException();
        public Task<Page> PopModalAsync() => throw new NotSupportedException();
        public Task<Page> PopModalAsync(bool animated) => throw new NotSupportedException();
        public Task PopToRootAsync() => throw new NotSupportedException();
        public Task PopToRootAsync(bool animated) => throw new NotSupportedException();
        public Task PushAsync(Page page) => throw new NotSupportedException();
        public Task PushAsync(Page page, bool animated) => throw new NotSupportedException();
        public Task PushModalAsync(Page page) => throw new NotSupportedException();
        public Task PushModalAsync(Page page, bool animated) => throw new NotSupportedException();
        public void RemovePage(Page page) => throw new NotSupportedException();
    }

    static int CountPopsTo(IReadOnlyList<Page> stack, IReadOnlyList<Page> modals, object vm) => (int)typeof(ShinyShellNavigator)
        .GetMethod("CountPopsTo", BindingFlags.NonPublic | BindingFlags.Static)!
        .Invoke(null, [new FakeNavigation(stack, modals), vm])!;

    static ContentPage Bound(object? vm = null) => new() { BindingContext = vm ?? new object() };


    [Fact]
    public void Pops_TheResultPage_AndEverythingAboveIt()
    {
        var vm = new PickViewModel();
        Page[] stack = [Bound(), Bound(), Bound(vm), Bound(), Bound()];

        CountPopsTo(stack, [], vm).ShouldBe(3);
    }


    [Fact]
    public void Pops_JustTheResultPage_OnTop()
    {
        var vm = new PickViewModel();
        CountPopsTo([Bound(), Bound(vm)], [], vm).ShouldBe(1);
    }


    [Fact]
    public void Pops_Nothing_WhenItIsGone_OrIsTheRoot()
    {
        var vm = new PickViewModel();
        CountPopsTo([Bound(), Bound()], [], vm).ShouldBe(0);
        CountPopsTo([Bound(vm)], [], vm).ShouldBe(0);
    }


    [Fact]
    public void Pops_AModalResultPage_AndTheModalsAboveIt()
    {
        var vm = new PickViewModel();
        CountPopsTo([Bound()], [Bound(), Bound(vm), Bound()], vm).ShouldBe(2);
        CountPopsTo([Bound()], [Bound(vm)], vm).ShouldBe(1);
    }


    [Fact]
    public void Pops_Nothing_WhenAModalCoversAStackPage()
    {
        // ".." would close the modal, not reach the page underneath it
        var vm = new PickViewModel();
        CountPopsTo([Bound(), Bound(vm)], [Bound()], vm).ShouldBe(0);
    }


    class UnmappedViewModel : PickViewModel { }
}
