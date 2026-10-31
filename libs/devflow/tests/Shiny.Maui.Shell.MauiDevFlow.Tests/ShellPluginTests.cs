using System.Net.Http;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Hosting;
using Shiny.Infrastructure;
using Shiny.Maui.Shell.MauiDevFlow;
using MauiShell = Microsoft.Maui.Controls.Shell;

namespace Shiny.MauiDevFlow.Tests;

public class ShellPluginTests
{
    const string Ns = ShellDevFlowExtension.ExtensionNamespace;

    readonly InlineMainThread mainThread = new();
    readonly GuardInterceptor guard = new();

    [Fact]
    public async Task Navigate_GoesThroughTheAppsNavigator_OnTheMainThread_WithTypedArgs()
    {
        await using var host = Start(o => o.RouteInfo = _ => [Details]);
        var navigator = Fake(host);
        var before = mainThread.Calls;

        var result = await host.CallAsync(Ns, "navigate", new { route = "details", args = new { ProductId = "42", note = "hi", flag = true } });

        Assert.True(result.GetProperty("navigated").GetBoolean());
        Assert.True(mainThread.Calls > before);
        var (uri, args) = Assert.Single(navigator.Navigations);
        Assert.Equal("details", uri);
        // The generated route info says ProductId is an int, so the ViewModel gets an int, not "42", under
        // the parameter's own name although the request said productId.
        Assert.Equal(42, args["ProductId"]);
        Assert.Equal("hi", args["note"]);
        Assert.Equal(true, args["flag"]);

        var completed = await host.WaitForEventAsync(Ns, "navigation", e => e.Str("kind") == "completed");
        Assert.Equal("plugin", completed.Str("source"));
        Assert.Equal("ok", completed.Str("outcome"));
        Assert.Equal("details", completed.Str("to"));

        var navigated = await host.WaitForEventAsync(Ns, "navigation", e => e.Str("kind") == "navigated");
        Assert.Equal("Push", navigated.Str("navigationType"));
        Assert.Equal(nameof(DetailsViewModel), navigated.Str("viewModel"));
        Assert.Contains("\"ProductId\":\"42\"", navigated.Str("parameters"));
    }

    [Fact]
    public async Task Navigate_RejectsAnArgThatDoesNotFitTheGeneratedType()
    {
        await using var host = Start(o => o.RouteInfo = _ => [Details]);

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "navigate", new { route = "details", args = new { ProductId = "abc" } }));

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, error.StatusCode);
        Assert.Empty(Fake(host).Navigations);
    }

    [Fact]
    public async Task AppNavigation_IsRecordedAsTheApps_WithParameters()
    {
        await using var host = Start();
        var navigator = host.Services.GetRequiredService<INavigator>();
        Assert.IsType<DevFlowNavigator>(navigator);

        Assert.True(await navigator.NavigateTo("details", args: ("ProductId", (object)7)));

        var call = await host.WaitForEventAsync(Ns, "navigation", e => e.Str("kind") == "call");
        Assert.Equal("app", call.Str("source"));
        Assert.Equal("NavigateTo", call.Str("method"));
        Assert.Contains("\"ProductId\":\"7\"", call.Str("parameters"));
        var completed = await host.WaitForEventAsync(Ns, "navigation", e => e.Str("kind") == "completed");
        Assert.Equal("app", completed.Str("source"));
        Assert.Equal("ok", completed.Str("outcome"));
        Assert.True(completed.GetProperty("durationMs").GetDouble() >= 0);
    }

    [Fact]
    public async Task Redirects_AreRecorded_WithTheDestinationTheyReplaced()
    {
        await using var host = Start();

        var result = await host.CallAsync(Ns, "navigate", new { route = "secret" });

        Assert.True(result.GetProperty("navigated").GetBoolean());
        Assert.Equal("//login", Fake(host).Location);

        var intercepted = await host.WaitForEventAsync(Ns, "navigation", e => e.Str("kind") == "intercepting");
        Assert.Equal("secret", intercepted.Str("to"));
        Assert.Equal(0, intercepted.GetProperty("redirectCount").GetInt32());

        var redirected = await host.WaitForEventAsync(Ns, "navigation", e => e.Str("kind") == "redirected");
        Assert.Equal("//login", redirected.Str("to"));
        Assert.Equal("secret", redirected.Str("redirectedFrom"));
        Assert.Equal(1, redirected.GetProperty("redirectCount").GetInt32());
        Assert.Equal(nameof(LoginViewModel), redirected.Str("viewModel"));

        // The plugin's interceptor runs first and never changes the outcome; the app's guard still decided.
        Assert.Equal(["secret", "//login"], guard.Seen);
    }

    [Fact]
    public async Task ACancelledNavigation_ReturnsFalse_AndIsRecordedAsCancelled()
    {
        await using var host = Start();

        var result = await host.CallAsync(Ns, "navigate", new { route = "blocked" });

        Assert.False(result.GetProperty("navigated").GetBoolean());
        Assert.NotNull(result.Str("note"));
        Assert.Empty(Fake(host).Navigations);
        var completed = await host.WaitForEventAsync(Ns, "navigation", e => e.Str("kind") == "completed");
        Assert.Equal("cancelled", completed.Str("outcome"));
        Assert.DoesNotContain(await host.ReadStreamAsync(Ns, "navigation"), e => e.Str("kind") == "navigating");
    }

    [Fact]
    public async Task AFailedNavigation_IsAnError_AndRecorded()
    {
        await using var host = Start();

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "navigate", new { route = "missing" }));

        Assert.Equal(System.Net.HttpStatusCode.InternalServerError, error.StatusCode);
        var completed = await host.WaitForEventAsync(Ns, "navigation", e => e.Str("kind") == "completed");
        Assert.Equal("error", completed.Str("outcome"));
        Assert.Contains("unable to figure out route", completed.Str("error"));
        var status = await host.CallAsync(Ns, "status");
        Assert.False(status.GetProperty("navigating").GetBoolean());
    }

    [Fact]
    public async Task GoBackAndPopToRoot_UseTheNavigator()
    {
        await using var host = Start();

        await host.CallAsync(Ns, "go_back", new { count = 2 });
        await host.CallAsync(Ns, "pop_to_root");

        Assert.Equal(["../..", ".."], Fake(host).Navigations.Select(n => n.Uri));
        var events = await host.ReadStreamAsync(Ns, "navigation");
        Assert.Contains(events, e => e.Str("kind") == "completed" && e.Str("method") == "GoBack" && e.Str("to") == "../..");
        Assert.Contains(events, e => e.Str("kind") == "completed" && e.Str("method") == "PopToRoot");
        Assert.Contains(events, e => e.Str("kind") == "navigated" && e.Str("navigationType") == "PopToRoot");
    }

    [Fact]
    public async Task ShiniesRealNavigator_IsWrapped_AndAnInterceptorsRefusalComesBackWithoutAShell()
    {
        // Shiny's own navigator needs a running Shell to move; a refusal never gets that far.
        await using var host = Start(realNavigator: true);
        var navigator = Assert.IsType<DevFlowNavigator>(host.Services.GetRequiredService<INavigator>());
        Assert.IsType<ShinyShellNavigator>(navigator.Inner);

        var result = await host.CallAsync(Ns, "navigate", new { route = "blocked" });

        Assert.False(result.GetProperty("navigated").GetBoolean());
        Assert.Contains("blocked", guard.Seen);
        var intercepted = await host.WaitForEventAsync(Ns, "navigation", e => e.Str("kind") == "intercepting");
        Assert.Equal("blocked", intercepted.Str("to"));
        Assert.Equal("Push", intercepted.Str("navigationType"));
        var completed = await host.WaitForEventAsync(Ns, "navigation", e => e.Str("kind") == "completed");
        Assert.Equal("cancelled", completed.Str("outcome"));
    }

    [Fact]
    public async Task Routes_ListShinyMaps_GeneratedInfo_AndAppLinks()
    {
        await using var host = Start(o => o.RouteInfo = _ => [Details]);

        var routes = await host.CallAsync(Ns, "routes");

        var registered = routes.GetProperty("registered").EnumerateArray().ToList();
        Assert.Equal(["details", "home", "login"], registered.Select(r => r.Str("route")));
        var details = registered[0];
        Assert.Equal(nameof(DetailsPage), details.Str("page"));
        Assert.Equal(nameof(DetailsViewModel), details.Str("viewModel"));
        Assert.True(details.GetProperty("registeredWithShell").GetBoolean());
        Assert.Equal("A product", details.Str("description"));
        var parameter = Assert.Single(details.GetProperty("parameters").EnumerateArray());
        Assert.Equal("ProductId", parameter.Str("name"));
        Assert.Equal("int", parameter.Str("type"));
        Assert.True(parameter.GetProperty("required").GetBoolean());
        Assert.False(registered[1].GetProperty("registeredWithShell").GetBoolean());

        var link = Assert.Single(routes.GetProperty("appLinks").EnumerateArray());
        Assert.Equal("product/{id}", link.Str("template"));
        Assert.Equal("details", link.Str("route"));
        Assert.True(routes.GetProperty("hasDescriptions").GetBoolean());
        // No Shell is running in a test, and the result says so rather than listing nothing silently.
        Assert.NotNull(routes.Str("note"));
    }

    [Fact]
    public async Task Stack_And_Status_ReadTheShell_WithViewModelValues()
    {
        await using var host = Start();
        var viewModel = new HomeViewModel { Greeting = "Hi there" };
        var shell = new MauiShell();
        shell.Items.Add(new ShellContent { Route = "home", Title = "Home", Content = new HomePage { BindingContext = viewModel, Title = "Home" } });
        host.Services.GetRequiredService<ShellDevFlowRecorder>().CurrentShell = () => shell;

        var stack = await host.CallAsync(Ns, "stack");

        var page = Assert.Single(stack.GetProperty("pages").EnumerateArray());
        Assert.Equal(nameof(HomePage), page.Str("page"));
        Assert.Equal(nameof(HomeViewModel), page.Str("viewModel"));
        Assert.Equal("home", page.Str("route"));
        Assert.False(page.GetProperty("modal").GetBoolean());
        var properties = page.GetProperty("properties");
        Assert.Equal("Hi there", properties.Str("Greeting"));
        Assert.Equal("3", properties.Str("Count"));
        Assert.Equal("List<String> (2 items)", properties.Str("Items"));
        // A throwing getter is reported, not fatal; commands are left out.
        Assert.Equal("<InvalidOperationException>", properties.Str("Broken"));
        Assert.False(properties.TryGetProperty("Refresh", out _));

        var routes = await host.CallAsync(Ns, "routes");
        var shellRoute = Assert.Single(routes.GetProperty("shell").EnumerateArray());
        Assert.Equal("home", shellRoute.Str("route"));
        Assert.Equal("//home", shellRoute.Str("uri"));
        Assert.True(shellRoute.GetProperty("current").GetBoolean());

        var status = await host.CallAsync(Ns, "status");
        Assert.True(status.GetProperty("shellActive").GetBoolean());
        Assert.Equal(nameof(HomeViewModel), status.Str("currentViewModel"));
        Assert.True(status.GetProperty("navigatorWrapped").GetBoolean());
        Assert.True(status.GetProperty("dialogsWrapped").GetBoolean());
        Assert.True(status.GetProperty("observingInterceptors").GetBoolean());
    }

    [Fact]
    public async Task Stack_WithoutAShell_SaysSo()
    {
        await using var host = Start();

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "stack"));

        Assert.Equal(System.Net.HttpStatusCode.Conflict, error.StatusCode);
    }

    [Fact]
    public async Task SimulatedDialogs_WaitForAnAnswer_AndTheAppGetsIt()
    {
        await using var host = Start(o => o.SimulateDialogs = true);
        var dialogs = host.Services.GetRequiredService<IDialogs>();

        var confirm = dialogs.Confirm("Delete", "Delete this order?", "Delete", "Keep");
        var listed = await host.CallAsync(Ns, "dialogs");
        var open = Assert.Single(listed.GetProperty("dialogs").EnumerateArray());
        Assert.Equal("Confirm", open.Str("kind"));
        Assert.Equal("Delete this order?", open.Str("message"));
        Assert.Equal(["Delete", "Keep"], open.GetProperty("buttons").EnumerateArray().Select(b => b.GetString()));
        Assert.True(open.GetProperty("simulated").GetBoolean());
        Assert.False(confirm.IsCompleted);

        var answer = await host.CallAsync(Ns, "answer_dialog", new { accept = false });

        Assert.False(await confirm.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal("Keep", answer.Str("answer"));
        Assert.Empty(((FakeDialogs)((DevFlowDialogs)dialogs).Inner).Shown);

        var prompt = dialogs.Prompt(null, "Your name?");
        var id = (await host.CallAsync(Ns, "dialogs")).GetProperty("dialogs")[0].GetProperty("id").GetInt32();
        await host.CallAsync(Ns, "answer_dialog", new { id, text = "Allan" });
        Assert.Equal("Allan", await prompt.WaitAsync(TimeSpan.FromSeconds(5)));

        var sheet = dialogs.ActionSheet("Share", "Cancel", null, "Mail", "Messages");
        await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "answer_dialog", new { button = "Fax" }));
        await host.CallAsync(Ns, "answer_dialog", new { button = "Messages" });
        Assert.Equal("Messages", await sheet.WaitAsync(TimeSpan.FromSeconds(5)));

        var closed = await host.WaitForEventAsync(Ns, "navigation", e => e.Str("kind") == "dialog_closed" && e.Str("method") == "Prompt");
        Assert.Equal("Allan", closed.Str("detail"));
        Assert.Equal("answered", closed.Str("outcome"));
    }

    [Fact]
    public async Task RealDialogs_PassThrough_AndCantBeAnsweredByThePlugin()
    {
        await using var host = Start();
        var dialogs = host.Services.GetRequiredService<IDialogs>();
        var fake = (FakeDialogs)((DevFlowDialogs)dialogs).Inner;
        fake.ConfirmAnswer = false;

        Assert.False(await dialogs.Confirm(null, "Sure?"));

        Assert.Equal(["confirm:Sure?"], fake.Shown);
        var shown = await host.WaitForEventAsync(Ns, "navigation", e => e.Str("kind") == "dialog");
        Assert.Equal("shown", shown.Str("outcome"));
        var closed = await host.WaitForEventAsync(Ns, "navigation", e => e.Str("kind") == "dialog_closed");
        Assert.Equal("No", closed.Str("detail"));

        // Turning simulation on affects the next dialog only; an empty list can't be answered.
        await host.CallAsync(Ns, "simulate_dialogs", new { enabled = true });
        var error = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "answer_dialog"));
        Assert.Equal(System.Net.HttpStatusCode.NotFound, error.StatusCode);
    }

    [Fact]
    public async Task RegisteredBeforeUseShinyShell_OnlyObservesNavigatorEvents_AndSaysSo()
    {
        await using var host = Start(pluginFirst: true);
        var navigator = host.Services.GetRequiredService<INavigator>();
        Assert.IsType<FakeNavigator>(navigator);
        await host.GetExtensionAsync(Ns);

        await navigator.NavigateTo("details");

        await host.WaitForEventAsync(Ns, "navigation", e => e.Str("kind") == "observing");
        await host.WaitForEventAsync(Ns, "navigation", e => e.Str("kind") == "navigated" && e.Str("to") == "details");
        var status = await host.CallAsync(Ns, "status");
        Assert.False(status.GetProperty("navigatorWrapped").GetBoolean());
        Assert.False(status.GetProperty("dialogsWrapped").GetBoolean());
        Assert.Contains("after AddShinyMauiShellDevFlow", status.Str("note"));
        await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "simulate_dialogs"));
    }

    [Fact]
    public async Task ParametersThatCantBeSerialized_DontBreakNavigation()
    {
        await using var host = Start(o => o.ObserveInterceptors = false);
        var navigator = host.Services.GetRequiredService<INavigator>();

        Assert.True(await navigator.NavigateTo("details", args: ("order", (object)new Unserializable())));

        var call = await host.WaitForEventAsync(Ns, "navigation", e => e.Str("kind") == "call");
        Assert.Contains("Unserializable", call.Str("parameters"));
        Assert.DoesNotContain(await host.ReadStreamAsync(Ns, "navigation"), e => e.Str("kind") == "intercepting");
    }

    [Fact]
    public async Task Tools_AreOrdered_AndMarked()
    {
        await using var host = Start();

        var descriptor = await host.GetExtensionAsync(Ns);

        Assert.Equal(
            ["status", "stack", "routes", "navigate", "go_back", "pop_to_root", "dialogs", "simulate_dialogs", "answer_dialog", "clear", "navigation_events"],
            descriptor.Tools.Select(t => t.Name));
        Assert.All(descriptor.Tools.Where(t => t.Name is "navigate" or "go_back" or "pop_to_root" or "simulate_dialogs" or "answer_dialog"),
            t => Assert.True(t.Annotations?.Destructive));
        Assert.All(descriptor.Tools.Where(t => t.Name is "status" or "stack" or "routes" or "dialogs"),
            t => Assert.True(t.Annotations?.ReadOnly));
        Assert.Equal("shell", descriptor.ToolPrefix);
    }

    [Fact]
    public async Task Clear_EmptiesTheFeed()
    {
        await using var host = Start();
        await host.CallAsync(Ns, "navigate", new { route = "details" });

        await host.CallAsync(Ns, "clear");

        Assert.Empty(await host.ReadStreamAsync(Ns, "navigation"));
    }

    static readonly GeneratedRouteInfo Details = new(
        "details",
        "A product",
        [new GeneratedRouteParameter("ProductId", "The product", "int", true)]);

    static FakeNavigator Fake(PluginHost host)
        => (FakeNavigator)((DevFlowNavigator)host.Services.GetRequiredService<INavigator>()).Inner;

    PluginHost Start(Action<ShellDevFlowOptions>? configure = null, bool realNavigator = false, bool pluginFirst = false)
    {
        var builder = MauiApp.CreateBuilder(useDefaults: false);
        builder.Services.AddLogging();
        if (pluginFirst)
            builder.Services.AddShinyMauiShellDevFlow(configure);

        // UseShinyShell registers the main thread with TryAdd; the tests run it inline.
        builder.Services.AddSingleton<IMainThread>(mainThread);
        // Shell's route table is process-wide; each test registers its routes again.
        Routing.UnRegisterRoute("details");
        builder.UseShinyShell(shell => shell
            .Add<HomePage, HomeViewModel>("home", registerRoute: false)
            .Add<DetailsPage, DetailsViewModel>("details")
            .Add<LoginPage, LoginViewModel>("login", registerRoute: false)
            .UseDialogs<FakeDialogs>()
            .AddNavigationInterceptor(guard)
            .AddAppLink<DetailsViewModel>("product/{id}", (_, _) => true));

        // Shiny's navigator needs a running Shell to move, so most tests stand a fake in for it.
        if (!realNavigator)
            builder.Services.AddSingleton<INavigator>(sp => new FakeNavigator(sp));

        // What the app adds in a debug build. The agent finds the plugin in the services.
        if (!pluginFirst)
            builder.Services.AddShinyMauiShellDevFlow(configure);

        return PluginHost.Start(builder.Services.BuildServiceProvider());
    }

    sealed class Unserializable
    {
        public string Value => throw new InvalidOperationException("no");
    }
}
