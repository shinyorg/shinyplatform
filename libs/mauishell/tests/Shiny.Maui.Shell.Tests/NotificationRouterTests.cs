using System.ComponentModel;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Shiny.Infrastructure;
using Shouldly;

namespace Shiny.Maui.Shell.Tests;


/// <summary>
/// <see cref="NotificationRouter"/> end to end, up to the point Shell would take over. A recording
/// interceptor that cancels stands in for Shell: it sees the URI and the bound ViewModel the
/// navigation would land on, and the router reports <see cref="AppLinkResult.Blocked"/>.
/// </summary>
public class NotificationRouterTests
{
    class OrderPage : ContentPage { }
    class InboxPage : ContentPage { }
    class ProductPage : ContentPage { }

    class TestViewModel : INotifyPropertyChanged
    {
#pragma warning disable CS0067
        public event PropertyChangedEventHandler? PropertyChanged;
#pragma warning restore CS0067
    }

    class OrderViewModel : TestViewModel
    {
        public int OrderId { get; set; }
        public string? Tab { get; set; }
    }

    class InboxViewModel : TestViewModel { }

    class ProductViewModel : TestViewModel
    {
        public int Id { get; set; }
    }

    class RecordingInterceptor : INavigationInterceptor
    {
        public List<(string Uri, object? ViewModel)> Seen { get; } = new();

        public Task<NavigationInterceptorResult> InterceptNavigationAsync(string uri, object? viewModel, CancellationToken cancellationToken)
        {
            this.Seen.Add((uri, viewModel));
            return Task.FromResult(NavigationInterceptorResult.Cancel());
        }
    }


    record Fixture(NotificationRouter Router, RecordingInterceptor Interceptor);


    /// <summary>The generated binder for OrderViewModel, written out by hand.</summary>
    static bool BindOrder(OrderViewModel vm, IReadOnlyDictionary<string, string> values)
    {
        if (!values.TryGetValue("OrderId", out var raw) || !int.TryParse(raw, out var id))
            return false;

        vm.OrderId = id;
        if (values.TryGetValue("Tab", out var tab))
            vm.Tab = tab;

        return true;
    }


    static Fixture Build(bool withAppLinks = false, string? defaultRoot = null, bool started = true, NotificationNavigationOptions? options = null)
    {
        var appBuilder = new ShinyAppBuilder(MauiApp.CreateBuilder(false));
        appBuilder.Add<OrderPage, OrderViewModel>("order");
        appBuilder.Add<InboxPage, InboxViewModel>("inbox", registerRoute: false);
        appBuilder.Add<ProductPage, ProductViewModel>("product");
        appBuilder.AddRouteBinder<OrderViewModel>(BindOrder);

        var interceptor = new RecordingInterceptor();
        var appLinkOptions = new AppLinkOptions { DefaultRoot = defaultRoot };

        var services = new ServiceCollection();
        services.AddTransient<OrderViewModel>();
        services.AddTransient<InboxViewModel>();
        services.AddTransient<ProductViewModel>();
        services.AddSingleton<INavigationInterceptor>(interceptor);
        services.AddSingleton<IApplication>(new Application());
        services.AddSingleton(appBuilder);
        services.AddSingleton(appLinkOptions);
        services.AddSingleton(sp => new ShinyShellNavigator(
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
        ));

        if (withAppLinks)
        {
            var registry = new AppLinkRegistry();
            registry.Add(new RegisteredAppLink(
                "product/{id}",
                "product",
                typeof(ProductViewModel),
                true,
                (vm, values) =>
                {
                    if (!values.TryGetValue("id", out var raw) || !int.TryParse(raw, out var id))
                        return false;
                    ((ProductViewModel)vm).Id = id;
                    return true;
                }
            ));
            services.AddSingleton(registry);
            services.AddSingleton(sp => new AppLinkRouter(
                NullLogger<AppLinkRouter>.Instance,
                registry,
                appLinkOptions,
                sp.GetRequiredService<ShinyShellNavigator>(),
                sp
            ));
            services.AddSingleton<IAppLinks>(sp => sp.GetRequiredService<AppLinkRouter>());
        }

        var sp = services.BuildServiceProvider();
        sp.GetRequiredService<ShinyShellNavigator>().Initialize(sp);

        var router = new NotificationRouter(
            NullLogger<NotificationRouter>.Instance,
            options ?? new NotificationNavigationOptions(),
            appLinkOptions,
            appBuilder,
            sp.GetRequiredService<ShinyShellNavigator>(),
            sp
        );
        router.Initialize(sp);

        if (started)
            FirstPageAppeared(router);

        return new Fixture(router, interceptor);
    }


    /// <summary>What the app's first PageAppearing does to the router - flush the cold-start queue.</summary>
    static void FirstPageAppeared(NotificationRouter router)
        => typeof(NotificationRouter)
            .GetMethod("OnPageAppearing", BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(router, [null, new ContentPage()]);


    static Dictionary<string, string> Payload(params (string Key, string Value)[] values)
        => values.ToDictionary(x => x.Key, x => x.Value);


    [Fact]
    public async Task Route_BindsPayloadValues_AndPushesRegisteredRoute()
    {
        var f = Build();

        var result = await f.Router.Handle(Payload(("route", "order"), ("orderid", "42"), ("TAB", "lines"), ("aps", "ignored")));

        result.ShouldBe(AppLinkResult.Blocked); // the stand-in interceptor
        var (uri, vm) = f.Interceptor.Seen.ShouldHaveSingleItem();
        uri.ShouldBe("order");
        var order = vm.ShouldBeOfType<OrderViewModel>();
        order.OrderId.ShouldBe(42);
        order.Tab.ShouldBe("lines");
    }


    [Fact]
    public async Task Route_ShellItem_IsSelectedAbsolutely()
    {
        var f = Build();

        await f.Router.Handle(Payload(("route", "inbox")));

        f.Interceptor.Seen.ShouldHaveSingleItem().Uri.ShouldBe("//inbox");
    }


    [Fact]
    public async Task Route_SpelledAbsolute_StillFollowsTheDeclaration()
    {
        var f = Build();

        await f.Router.Handle(Payload(("route", "//order"), ("orderId", "1")));

        f.Interceptor.Seen.ShouldHaveSingleItem().Uri.ShouldBe("order");
    }


    [Fact]
    public async Task Route_SpelledAsItsShellPath_ResolvesTheLastSegment()
    {
        var f = Build();

        await f.Router.Handle(Payload(("route", "//main/order?ignored=1"), ("orderId", "1")));

        f.Interceptor.Seen.ShouldHaveSingleItem().Uri.ShouldBe("order");
    }


    [Theory]
    [InlineData("home", "home")]
    [InlineData("/home", "home")]
    [InlineData("//home", "home")]
    [InlineData("//main/home", "home")]
    [InlineData(" main/home/ ", "home")]
    [InlineData("home?tab=2", "home")]
    [InlineData("//main/home#top", "home")]
    [InlineData("//", "")]
    public void TargetRoute_IsTheLastSegment(string value, string expected)
        => NotificationRouter.TargetRoute(value).ShouldBe(expected);


    [Fact]
    public void AppLinkOptions_FromUseAppLinks_ApplyWithoutAnyLinkTemplates()
    {
        // An app that only uses notification taps still wants its DefaultRoot under a cold start.
        var maui = MauiApp.CreateBuilder(false);
        var app = new ShinyAppBuilder(maui).UseAppLinks(o => o.DefaultRoot = "//home");
        typeof(ShinyAppBuilder)
            .GetMethod("RegisterDependencies", BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(app, null);

        var sp = maui.Services.BuildServiceProvider();
        sp.GetRequiredService<AppLinkOptions>().DefaultRoot.ShouldBe("//home");
    }


    [Fact]
    public async Task ColdStart_TapRacingTheFirstPage_IsNeverLost()
    {
        // Handle on a background thread while the first page appears on another - whichever wins,
        // the tap is either queued and flushed, or navigated directly. Never dropped.
        for (var i = 0; i < 50; i++)
        {
            var f = Build(started: false);
            using var go = new ManualResetEventSlim();
            var tap = Task.Run(async () =>
            {
                go.Wait();
                return await f.Router.Handle(Payload(("route", "order"), ("orderId", $"{i}")));
            });
            var appear = Task.Run(() =>
            {
                go.Wait();
                FirstPageAppeared(f.Router);
            });
            go.Set();
            await Task.WhenAll(tap, appear);

            for (var w = 0; w < 100 && f.Interceptor.Seen.Count == 0; w++)
                await Task.Delay(5);
            f.Interceptor.Seen.Count.ShouldBe(1, $"iteration {i}");
        }
    }


    [Fact]
    public async Task Route_MissingRequiredValue_IsUnhandled()
    {
        var f = Build();

        var result = await f.Router.Handle(Payload(("route", "order"), ("orderId", "not-a-number")));

        result.ShouldBe(AppLinkResult.Unhandled);
        f.Interceptor.Seen.ShouldBeEmpty();
    }


    [Fact]
    public async Task Route_Unknown_IsUnhandled()
    {
        var f = Build();

        (await f.Router.Handle(Payload(("route", "nope")))).ShouldBe(AppLinkResult.Unhandled);
        f.Interceptor.Seen.ShouldBeEmpty();
    }


    [Fact]
    public async Task NoNavigationKeys_IsUnhandled()
    {
        var f = Build();

        (await f.Router.Handle(Payload(("title", "hello")))).ShouldBe(AppLinkResult.Unhandled);
        (await f.Router.Handle(Payload(("route", " ")))).ShouldBe(AppLinkResult.Unhandled);
        f.Interceptor.Seen.ShouldBeEmpty();
    }


    [Fact]
    public async Task Link_RelativePath_MatchesAppLinkTemplates()
    {
        var f = Build(withAppLinks: true);

        var result = await f.Router.Handle(Payload(("link", "product/7")));

        result.ShouldBe(AppLinkResult.Blocked);
        var (uri, vm) = f.Interceptor.Seen.ShouldHaveSingleItem();
        uri.ShouldBe("product");
        vm.ShouldBeOfType<ProductViewModel>().Id.ShouldBe(7);
    }


    [Fact]
    public async Task Link_Absolute_MatchesAppLinkTemplates()
    {
        var f = Build(withAppLinks: true);

        await f.Router.Handle(Payload(("link", "https://example.com/product/9")));

        f.Interceptor.Seen.ShouldHaveSingleItem().ViewModel.ShouldBeOfType<ProductViewModel>().Id.ShouldBe(9);
    }


    [Fact]
    public async Task Link_WinsOverRoute()
    {
        var f = Build(withAppLinks: true);

        await f.Router.Handle(Payload(("link", "product/3"), ("route", "inbox")));

        f.Interceptor.Seen.ShouldHaveSingleItem().ViewModel.ShouldBeOfType<ProductViewModel>();
    }


    [Fact]
    public async Task Link_WithoutAppLinks_IsUnhandled()
    {
        var f = Build(withAppLinks: false);

        (await f.Router.Handle(Payload(("link", "product/3")))).ShouldBe(AppLinkResult.Unhandled);
    }


    [Fact]
    public async Task ColdStart_IsQueued_ThenPushedOntoDefaultRoot()
    {
        var f = Build(defaultRoot: "//main/home", started: false);

        var result = await f.Router.Handle(Payload(("route", "order"), ("orderId", "5")));

        result.ShouldBe(AppLinkResult.Navigated); // will be acted on
        f.Interceptor.Seen.ShouldBeEmpty();

        FirstPageAppeared(f.Router);
        await Task.Delay(50);

        f.Interceptor.Seen.ShouldHaveSingleItem().Uri.ShouldBe("//main/home/order");
    }


    [Fact]
    public async Task SameTapTwice_IsDeduplicated()
    {
        var f = Build();
        var payload = Payload(("route", "order"), ("orderId", "5"));

        await f.Router.Handle(payload);
        (await f.Router.Handle(payload)).ShouldBe(AppLinkResult.Navigated);

        f.Interceptor.Seen.Count.ShouldBe(1);
    }


    [Fact]
    public async Task CustomKeys_AreHonoured()
    {
        var f = Build(options: new NotificationNavigationOptions { RouteKey = "screen", LinkKey = "url" });

        await f.Router.Handle(Payload(("screen", "inbox")));

        f.Interceptor.Seen.ShouldHaveSingleItem().Uri.ShouldBe("//inbox");
    }


    [Fact]
    public void CanHandle_ResolvesWithoutNavigating()
    {
        var f = Build(withAppLinks: true);

        f.Router.CanHandle(Payload(("route", "order"))).ShouldBeTrue();
        f.Router.CanHandle(Payload(("route", "nope"))).ShouldBeFalse();
        f.Router.CanHandle(Payload(("link", "product/1"))).ShouldBeTrue();
        f.Router.CanHandle(Payload(("link", "unknown/1/2"))).ShouldBeFalse();
        f.Router.CanHandle(Payload(("title", "x"))).ShouldBeFalse();
        f.Interceptor.Seen.ShouldBeEmpty();
    }


    [Theory]
    [InlineData("product/42", "shiny-notification://product/42")]
    [InlineData("/product/42?tab=reviews", "shiny-notification://product/42?tab=reviews")]
    [InlineData("myapp://product/42", "myapp://product/42")]
    [InlineData("https://example.com/p/1", "https://example.com/p/1")]
    public void TryParseLink_GivesPathsAScheme(string link, string expected)
    {
        NotificationRouter.TryParseLink(link, out var uri).ShouldBeTrue();
        uri.ToString().ShouldBe(expected);
    }
}
