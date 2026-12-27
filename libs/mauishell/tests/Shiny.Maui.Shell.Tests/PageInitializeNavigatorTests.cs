using System.ComponentModel;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Shiny.Infrastructure;
using Shouldly;

namespace Shiny.Maui.Shell.Tests;


/// <summary>
/// <see cref="IPageInitialize"/> through the navigator - the state it keeps across page appearing,
/// page removal, ViewModel binding, pinned and re-used ViewModels and dialogs. Page events are
/// replayed into the navigator's Application handlers the way MAUI raises them.
/// </summary>
public class PageInitializeNavigatorTests
{
    class OrderPage : ContentPage { }
    class PickPage : ContentPage { }

    /// <summary>Records every hook in order; its load waits on <see cref="Gate"/>.</summary>
    class OrderViewModel : INotifyPropertyChanged, IPageInitialize, IPageLifecycleAware, IDisposable
    {
#pragma warning disable CS0067
        public event PropertyChangedEventHandler? PropertyChanged;
#pragma warning restore CS0067
        public List<string> Log { get; } = new();
        public List<CancellationToken> Tokens { get; } = new();
        public TaskCompletionSource Gate { get; private set; } = NewGate();
        public int Loads => this.Log.Count(x => x == "OnInitialize");
        public bool IsBusy { get; private set; }

        static TaskCompletionSource NewGate() => new(TaskCreationOptions.RunContinuationsAsynchronously);
        public void ResetGate() => this.Gate = NewGate();

        public async Task OnInitialize(CancellationToken cancellationToken)
        {
            this.Log.Add("OnInitialize");
            this.Tokens.Add(cancellationToken);
            this.IsBusy = true;
            using var registration = cancellationToken.Register(() => this.Log.Add("cancelled"));
            try
            {
                await this.Gate.Task.WaitAsync(cancellationToken);
                this.Log.Add("loaded");
            }
            finally
            {
                this.IsBusy = false;
            }
        }

        public void OnAppearing() => this.Log.Add($"OnAppearing busy={this.IsBusy}");
        public void OnDisappearing() => this.Log.Add("OnDisappearing");
        public void Dispose() => this.Log.Add("Dispose");
    }

    class PickViewModel : INotifyPropertyChanged, IDialogAware<string>, IPageInitialize, IPageLifecycleAware
    {
#pragma warning disable CS0067
        public event PropertyChangedEventHandler? PropertyChanged;
#pragma warning restore CS0067
        public event EventHandler<string>? Completed;
        public event EventHandler? Cancelled;
        public List<string> Log { get; } = new();
        public CancellationToken Token { get; private set; }
        public TaskCompletionSource Gate { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task OnInitialize(CancellationToken cancellationToken)
        {
            this.Log.Add("OnInitialize");
            this.Token = cancellationToken;
            await this.Gate.Task.WaitAsync(cancellationToken);
            this.Log.Add("loaded");
        }

        public void OnAppearing() => this.Log.Add("OnAppearing");
        public void OnDisappearing() => this.Log.Add("OnDisappearing");
        public void Pick(string value) => this.Completed?.Invoke(this, value);
        public void Cancel() => this.Cancelled?.Invoke(this, EventArgs.Empty);
    }


    /// <summary>
    /// Stands in for a popup / overlay presenter (<see cref="ViewDialogPresenter"/>): the page never
    /// enters the tree, so the navigator never sees it appear or be removed.
    /// </summary>
    class OverlayPresenter : IDialogPresenter
    {
        TaskCompletionSource? userDismissed;
        public object? ViewModel { get; private set; }
        public bool InitializeStartedBeforePresent { get; private set; }
        public PageInitializer Initializer { get; set; } = null!;

        public async Task Present(Page page, object viewModel, CancellationToken dismiss)
        {
            this.ViewModel = viewModel;
            this.InitializeStartedBeforePresent = this.Initializer.HasStarted(viewModel);
            (viewModel as IPageLifecycleAware)?.OnAppearing();
            this.userDismissed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await using var registration = dismiss.Register(() => this.userDismissed.TrySetResult());
            await this.userDismissed.Task;
            (viewModel as IPageLifecycleAware)?.OnDisappearing();
        }

        public void UserDismiss() => this.userDismissed?.TrySetResult();
    }


    sealed record Fixture(
        ShinyShellNavigator Navigator,
        IServiceProvider Services,
        PageInitializer Initializer,
        ShellNavigationConfigurator Configurator,
        OverlayPresenter Presenter
    )
    {
        public void Appear(Page page) => Invoke("AppOnPageAppearing", page);
        public void Disappear(Page page) => Invoke("AppOnPageDisappearing", page);
        public void Remove(Page page) => Invoke("AppOnDescendantRemoved", new ElementEventArgs(page));

        void Invoke(string method, object arg) => typeof(ShinyShellNavigator)
            .GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(this.Navigator, [null, arg]);
    }


    static Fixture Build(bool singletonOrder = false)
    {
        var appBuilder = new ShinyAppBuilder(MauiApp.CreateBuilder(false))
            .Add<OrderPage, OrderViewModel>("order")
            .Add<PickPage, PickViewModel>("pick");

        var initializer = new PageInitializer(NullLogger<PageInitializer>.Instance);
        var presenter = new OverlayPresenter { Initializer = initializer };
        var configurator = new ShellNavigationConfigurator();

        var services = new ServiceCollection();
        services.AddTransient<OrderPage>();
        services.AddTransient<PickPage>();
        if (singletonOrder)
            services.AddSingleton<OrderViewModel>();
        else
            services.AddTransient<OrderViewModel>();
        services.AddTransient<PickViewModel>();
        services.AddSingleton<IDialogPresenter>(presenter);
        services.AddSingleton<IApplication>(new Application());
        var sp = services.BuildServiceProvider();

        var navigator = new ShinyShellNavigator(
            NullLogger<ShinyShellNavigator>.Instance,
            appBuilder,
            new ShellTabBadgeManager(),
            configurator,
            new NavigationInterceptorPipeline(
                NullLogger<NavigationInterceptorPipeline>.Instance,
                sp,
                appBuilder,
                new NavigationContextAccessor()
            ),
            new NavigationObservers(NullLogger<NavigationObservers>.Instance, sp),
            new DialogObservers(NullLogger<DialogObservers>.Instance, sp),
            initializer
        );
        navigator.Initialize(sp);
        return new Fixture(navigator, sp, initializer, configurator, presenter);
    }


    // --- pages ------------------------------------------------------------------------------------

    [Fact]
    public void FirstAppearance_StartsIt_BeforeOnAppearing()
    {
        var f = Build();
        var vm = new OrderViewModel();
        var page = new OrderPage { BindingContext = vm };

        f.Appear(page);

        // the synchronous part (IsBusy = true) has run by the time OnAppearing sees the ViewModel
        vm.Log.ShouldBe(["OnInitialize", "OnAppearing busy=True"]);
    }


    [Fact]
    public async Task Reappearing_DoesNotReload_WhileLoadingOrAfter()
    {
        var f = Build();
        var vm = new OrderViewModel();
        var page = new OrderPage { BindingContext = vm };

        f.Appear(page);
        f.Disappear(page);   // pushed something over it
        f.Appear(page);      // came back while still loading
        vm.Gate.SetResult();
        await WaitFor(() => vm.Log.Contains("loaded"));
        f.Disappear(page);
        f.Appear(page);      // came back after it loaded

        vm.Loads.ShouldBe(1);
        vm.Log.ShouldNotContain("cancelled");
    }


    [Fact]
    public async Task RemovedWhileLoading_CancelsTheToken_ThenDisposes()
    {
        var f = Build();
        var vm = new OrderViewModel();
        var page = new OrderPage { BindingContext = vm };

        f.Appear(page);
        f.Disappear(page);
        f.Remove(page);
        await WaitFor(() => !vm.IsBusy);

        vm.Tokens.Single().IsCancellationRequested.ShouldBeTrue();
        // cancelled before Dispose, so a load never runs on against a disposed ViewModel
        vm.Log.IndexOf("cancelled").ShouldBeLessThan(vm.Log.IndexOf("Dispose"));
        vm.Log.ShouldNotContain("loaded");
    }


    [Fact]
    public async Task RemovedAfterLoading_JustDisposes()
    {
        var f = Build();
        var vm = new OrderViewModel();
        var page = new OrderPage { BindingContext = vm };

        f.Appear(page);
        vm.Gate.SetResult();
        await WaitFor(() => vm.Log.Contains("loaded"));
        f.Remove(page);

        vm.Log.ShouldNotContain("cancelled");
        vm.Log.ShouldContain("Dispose");
    }


    [Fact]
    public void RemovedBeforeEverAppearing_IsHarmless()
    {
        // pushed and popped again before it ever showed - nothing started, nothing to cancel
        var f = Build();
        var vm = new OrderViewModel();
        var page = new OrderPage { BindingContext = vm };

        f.Remove(page);

        vm.Loads.ShouldBe(0);
        f.Initializer.HasStarted(vm).ShouldBeFalse();
    }


    [Fact]
    public async Task SingletonViewModel_PoppedMidLoad_LoadsAgainOnItsNextPage()
    {
        var f = Build(singletonOrder: true);
        var vm = f.Services.GetRequiredService<OrderViewModel>();

        var page1 = new OrderPage();
        f.Appear(page1);                  // binds the singleton
        page1.BindingContext.ShouldBeSameAs(vm);
        f.Remove(page1);                  // backed out before it loaded
        await WaitFor(() => !vm.IsBusy);

        var page2 = new OrderPage();
        f.Appear(page2);
        page2.BindingContext.ShouldBeSameAs(vm);

        vm.Loads.ShouldBe(2);
        vm.Tokens[1].IsCancellationRequested.ShouldBeFalse();
        vm.Gate.SetResult();
        await WaitFor(() => vm.Log.Contains("loaded"));
    }


    [Fact]
    public async Task SingletonViewModel_Loaded_IsNotReloadedOnItsNextPage()
    {
        var f = Build(singletonOrder: true);
        var vm = f.Services.GetRequiredService<OrderViewModel>();

        var page1 = new OrderPage();
        f.Appear(page1);
        vm.Gate.SetResult();
        await WaitFor(() => vm.Log.Contains("loaded"));
        f.Remove(page1);

        f.Appear(new OrderPage());

        vm.Loads.ShouldBe(1);
    }


    [Fact]
    public void UnboundPage_GetsItsViewModel_AndThatInstanceIsInitialized()
    {
        var f = Build();
        var page = new OrderPage();

        f.Appear(page);

        var vm = page.BindingContext.ShouldBeOfType<OrderViewModel>();
        vm.Loads.ShouldBe(1);
    }


    [Fact]
    public void PinnedViewModel_IsTheOneInitialized()
    {
        // NavigateTo<TViewModel>(configure) pins the configured instance; it, not a fresh one from
        // DI, is bound - and initialized - when the page appears.
        var f = Build();
        var pinned = new OrderViewModel();
        using var pin = f.Configurator.EnqueueResolved(pinned);
        var page = new OrderPage();

        f.Appear(page);

        page.BindingContext.ShouldBeSameAs(pinned);
        pinned.Loads.ShouldBe(1);
    }


    [Fact]
    public void InitialPage_ReportedTwice_StartsOnce()
    {
        // Initialize replays the page that appeared before the navigator subscribed; MAUI may then
        // raise PageAppearing for it as well.
        var f = Build();
        var vm = new OrderViewModel();
        var page = new OrderPage { BindingContext = vm };

        f.Appear(page);
        f.Appear(page);

        vm.Loads.ShouldBe(1);
    }


    [Fact]
    public void UnmappedPage_WithItsOwnViewModel_IsInitialized()
    {
        var f = Build();
        var vm = new OrderViewModel();

        f.Appear(new ContentPage { BindingContext = vm });

        vm.Loads.ShouldBe(1);
    }


    [Fact]
    public async Task InheritedViewModel_IsNotStarted_CancelledOrDisposed_ByAChildPage()
    {
        // The parent (the Shell, a TabbedPage) owns this ViewModel. A child page with no ViewModel of
        // its own inherits it - appearing must not start it, and being removed must neither cancel
        // the parent's load nor dispose the parent's ViewModel.
        var f = Build();
        var vm = new OrderViewModel();
        var parent = new ContentPage { BindingContext = vm };
        var child = new ContentPage { Parent = parent };
        child.BindingContext.ShouldBeSameAs(vm);

        f.Appear(child);
        vm.Loads.ShouldBe(0);

        f.Appear(parent);
        vm.Loads.ShouldBe(1);

        f.Remove(child);
        vm.Log.ShouldNotContain("cancelled");
        vm.Log.ShouldNotContain("Dispose");

        vm.Gate.SetResult();
        await WaitFor(() => vm.Log.Contains("loaded"));
    }


    // --- dialogs ----------------------------------------------------------------------------------

    [Fact]
    public async Task Dialog_InAnOverlayPresenter_IsInitialized_BeforeItShows()
    {
        var f = Build();

        var showing = f.Navigator.ShowDialog<PickViewModel, string>();
        await WaitFor(() => f.Presenter.ViewModel != null);
        var vm = (PickViewModel)f.Presenter.ViewModel!;

        f.Presenter.InitializeStartedBeforePresent.ShouldBeTrue();
        vm.Log.ShouldBe(["OnInitialize", "OnAppearing"]);

        vm.Gate.SetResult();
        await WaitFor(() => vm.Log.Contains("loaded"));
        vm.Pick("red");

        (await showing).Value.ShouldBe("red");
        vm.Token.IsCancellationRequested.ShouldBeFalse("it had finished - there was nothing to cancel");
    }


    [Fact]
    public async Task Dialog_ClosedWhileLoading_CancelsTheLoad()
    {
        var f = Build();

        var showing = f.Navigator.ShowDialog<PickViewModel, string>();
        await WaitFor(() => f.Presenter.ViewModel != null);
        var vm = (PickViewModel)f.Presenter.ViewModel!;

        vm.Cancel();
        (await showing).IsCancelled.ShouldBeTrue();

        vm.Token.IsCancellationRequested.ShouldBeTrue();
        vm.Log.ShouldNotContain("loaded");
    }


    [Fact]
    public async Task Dialog_DismissedByTheUser_CancelsTheLoad()
    {
        var f = Build();

        var showing = f.Navigator.ShowDialog<PickViewModel, string>();
        await WaitFor(() => f.Presenter.ViewModel != null);
        var vm = (PickViewModel)f.Presenter.ViewModel!;

        f.Presenter.UserDismiss();
        (await showing).IsCancelled.ShouldBeTrue();

        vm.Token.IsCancellationRequested.ShouldBeTrue();
    }


    [Fact]
    public async Task Dialog_CallerCancels_CancelsTheLoad()
    {
        var f = Build();
        using var cts = new CancellationTokenSource();

        var showing = f.Navigator.ShowDialog<PickViewModel, string>(cancellationToken: cts.Token);
        await WaitFor(() => f.Presenter.ViewModel != null);
        var vm = (PickViewModel)f.Presenter.ViewModel!;

        await cts.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(showing);

        vm.Token.IsCancellationRequested.ShouldBeTrue();
    }


    [Fact]
    public async Task Dialog_ThatCompletesDuringConfigure_StillCancelsItsLoad()
    {
        var f = Build();
        PickViewModel? vm = null;

        var result = await f.Navigator.ShowDialog<PickViewModel, string>(x =>
        {
            vm = x;
            x.Pick("early");
        });

        result.Value.ShouldBe("early");
        if (vm!.Log.Contains("OnInitialize"))
            vm.Token.IsCancellationRequested.ShouldBeTrue();
        f.Initializer.HasStarted(vm).ShouldBeFalse("nothing may be left running for a closed dialog");
    }


    [Fact]
    public async Task Dialog_PageThatAlsoAppears_StartsOnce()
    {
        // ShellModalDialogPresenter: ShowDialog starts it, then the modal page appears and the
        // navigator's PageAppearing handler sees the same ViewModel.
        var f = Build();

        var showing = f.Navigator.ShowDialog<PickViewModel, string>();
        await WaitFor(() => f.Presenter.ViewModel != null);
        var vm = (PickViewModel)f.Presenter.ViewModel!;

        f.Appear(new PickPage { BindingContext = vm });

        vm.Log.Count(x => x == "OnInitialize").ShouldBe(1);
        vm.Pick("blue");
        await showing;
    }


    // --- DI ----------------------------------------------------------------------------------------

    [Fact]
    public void UseShinyShell_GivesTheNavigatorTheRegisteredInitializer()
    {
        var builder = MauiApp.CreateBuilder(false);
        builder.UseShinyShell(x => x.Add<OrderPage, OrderViewModel>("order"));
        builder.Services.AddLogging();
        var sp = builder.Services.BuildServiceProvider();

        var navigator = sp.GetRequiredService<ShinyShellNavigator>();
        var initializer = sp.GetRequiredService<PageInitializer>();

        var field = typeof(ShinyShellNavigator)
            .GetFields(BindingFlags.NonPublic | BindingFlags.Instance)
            .Single(x => x.FieldType == typeof(PageInitializer));
        field.GetValue(navigator).ShouldBeSameAs(initializer, "the 8-parameter constructor must win over the v8.0 one");
    }


    [Fact]
    public void TheV80Constructor_StillBuildsAWorkingNavigator()
    {
        var appBuilder = new ShinyAppBuilder(MauiApp.CreateBuilder(false)).Add<OrderPage, OrderViewModel>("order");
        var services = new ServiceCollection();
        services.AddTransient<OrderViewModel>();
        services.AddSingleton<IApplication>(new Application());
        var sp = services.BuildServiceProvider();

        var navigator = new ShinyShellNavigator(
            NullLogger<ShinyShellNavigator>.Instance,
            appBuilder,
            new ShellTabBadgeManager(),
            new ShellNavigationConfigurator(),
            new NavigationInterceptorPipeline(NullLogger<NavigationInterceptorPipeline>.Instance, sp, appBuilder, new NavigationContextAccessor()),
            new NavigationObservers(NullLogger<NavigationObservers>.Instance, sp),
            new DialogObservers(NullLogger<DialogObservers>.Instance, sp)
        );
        navigator.Initialize(sp);

        var vm = new OrderViewModel();
        typeof(ShinyShellNavigator)
            .GetMethod("AppOnPageAppearing", BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(navigator, [null, new OrderPage { BindingContext = vm }]);
        vm.Loads.ShouldBe(1);
    }


    static async Task WaitFor(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++)
            await Task.Delay(10);

        condition().ShouldBeTrue("timed out waiting for the condition");
    }
}
