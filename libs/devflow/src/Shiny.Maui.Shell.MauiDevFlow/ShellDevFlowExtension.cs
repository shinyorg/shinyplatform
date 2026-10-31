using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.Infrastructure;
using Shiny.MauiDevFlow;
using MauiShell = Microsoft.Maui.Controls.Shell;

namespace Shiny.Maui.Shell.MauiDevFlow;

/// <summary>
/// DevFlow plugin for Shiny.Maui.Shell. Registered by
/// <see cref="ShellDevFlowServiceCollectionExtensions.AddShinyMauiShellDevFlow"/>.
/// </summary>
public sealed class ShellDevFlowExtension(ShellDevFlowRecorder recorder, ShellRouteCatalog catalog, IServiceProvider services)
    : DevFlowExtension(
        ExtensionNamespace,
        "Shiny.Maui.Shell: where the app is (route, navigation stack, each page's ViewModel and its values), the routes it can go to, navigation by route with parameters the ViewModel receives, a feed of every navigation with redirects and cancellations, and dialogs an AI agent can answer.")
{
    /// <summary>The DevFlow namespace the plugin is served under.</summary>
    public const string ExtensionNamespace = "org.shiny.shell";

    const string Category = "navigation";

    INavigator? observed;
    EventHandler<NavigationEventArgs>? onNavigating;
    EventHandler<NavigatedEventArgs>? onNavigated;

    /// <summary>Tools are published to MCP as <c>ext_shell_*</c>.</summary>
    public override string? ToolPrefix => "shell";

    /// <inheritdoc />
    protected override void Configure(IDevFlowExtensionBuilder builder)
    {
        builder.MapTool(
            "status",
            "Where the app is now: the Shell location (URI), the current page and its ViewModel, whether a navigation is in progress, the last completed navigation, and how many dialogs are waiting. Call this first, and after any navigation to confirm where the app landed.",
            "GET",
            "/status",
            _ => OnMainThread(GetStatus),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "stack",
            "The navigation stack from the root page up, then any modal pages: each page's type, route, title and ViewModel type, and (unless properties=false) a summary of the ViewModel's public property values, so you can check what a screen is showing without a screenshot.",
            "GET",
            "/stack",
            request => OnMainThread(() =>
            {
                if (recorder.CurrentShell() is not { } shell)
                    return NoShell();
                return DevFlowResponse.Json(ShellInspector.Stack(shell, AppBuilder(), recorder.Options, request.GetBool("properties", true)));
            }),
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "properties": { "type": "boolean", "description": "Include each ViewModel's public property values. Defaults to true." }
                  }
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "routes",
            "Every route the app can navigate to: routes registered with Shiny (route, page, ViewModel, and description and parameters when the app passes its generated route info), the tabs and flyout items declared in AppShell with the absolute URI that selects each, app link templates and home screen shortcuts. Use a route from here with navigate.",
            "GET",
            "/routes",
            _ => OnMainThread(() => DevFlowResponse.Json(catalog.GetRoutes(recorder.CurrentShell()))),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "navigate",
            "Navigates the app to a route through Shiny's INavigator, exactly as the app's own code would: interceptors run, and the ViewModel receives args as navigation parameters. Pushes onto the stack by default; root=true resets the stack to the route (use the //uri from routes for a tab). Several segments can be given as a/b. Returns whether the navigation happened (false means an interceptor or the page being left refused it) and where the app is afterwards.",
            "POST",
            "/navigate",
            Navigate,
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "required": ["route"],
                  "properties": {
                    "route": { "type": "string", "description": "A route from the routes tool, such as Details, or an absolute URI such as //home." },
                    "args": { "type": "object", "description": "Navigation parameters by name. Strings, numbers and booleans are passed as such; with generated route info, strings are converted to the parameter's type." },
                    "root": { "type": "boolean", "description": "Reset the navigation stack to this route instead of pushing. Defaults to false." }
                  }
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "go_back",
            "Goes back one page (or count pages) through INavigator, as the app's back navigation would. Interceptors and the page's INavigationConfirmation can refuse it.",
            "POST",
            "/go-back",
            request => Navigation(n => n.GoBack(Math.Max(1, request.GetInt("count", 1)))),
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "count": { "type": "integer", "minimum": 1, "description": "How many pages to go back. Defaults to 1." }
                  }
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "pop_to_root",
            "Returns to the root page of the current tab through INavigator.",
            "POST",
            "/pop-to-root",
            _ => Navigation(n => n.PopToRoot()),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "dialogs",
            "Dialogs the app has open through Shiny's IDialogs (alert, confirm, prompt, action sheet): id, kind, title, message, the buttons, and whether it is simulated. Only simulated dialogs can be answered with answer_dialog.",
            "GET",
            "/dialogs",
            _ => Task.FromResult(DevFlowResponse.Json(new DialogList(
                recorder.SimulatingDialogs,
                services.GetService<IDialogs>() is DevFlowDialogs,
                recorder.PendingDialogs.Select(DialogSummary.From).ToList()))),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "simulate_dialogs",
            "Turns dialog simulation on or off. With it on, the app's alerts, confirms, prompts and action sheets show nothing on screen and wait for answer_dialog, so an AI agent can get through flows that ask the user something. Dialogs already on screen are not affected.",
            "POST",
            "/simulate-dialogs",
            request =>
            {
                if (services.GetService<IDialogs>() is not DevFlowDialogs)
                    return Task.FromResult(DialogsNotWrapped());

                recorder.SimulatingDialogs = request.GetBool("enabled", true);
                recorder.Publish(new ShellEvent(recorder.SimulatingDialogs ? "simulation_on" : "simulation_off", "plugin"));
                return Task.FromResult(DevFlowResponse.Json(new DialogList(recorder.SimulatingDialogs, true, recorder.PendingDialogs.Select(DialogSummary.From).ToList())));
            },
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "enabled": { "type": "boolean", "description": "True to simulate dialogs, false to show them again. Defaults to true." }
                  }
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "answer_dialog",
            "Answers a simulated dialog as the user would, and the app's awaiting code continues with that answer. Without id, answers the oldest. Alert: any answer dismisses it. Confirm: accept=true or false. Prompt: text, or accept=false to cancel. Action sheet: button with the exact button text, or accept=false for the cancel button.",
            "POST",
            "/answer-dialog",
            request => Task.FromResult(AnswerDialog(request)),
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "id": { "type": "integer", "description": "The dialog id from dialogs. Defaults to the oldest open dialog." },
                    "accept": { "type": "boolean", "description": "Accept (true) or cancel (false). Defaults to true." },
                    "text": { "type": "string", "description": "For a prompt, what the user types." },
                    "button": { "type": "string", "description": "For an action sheet or confirm, the button text to press." }
                  }
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "clear",
            "Empties the plugin's event feed. Navigation and open dialogs are not affected.",
            "POST",
            "/clear",
            _ =>
            {
                recorder.Clear();
                return Task.FromResult(DevFlowResponse.Ok("Cleared"));
            },
            annotations: Tool.Housekeeping(Category));

        builder.MapStream(
            "navigation",
            "Every navigation as it happens: INavigator calls and how they ended (ok, cancelled by an interceptor, error), interception of each destination including tab, flyout and back button navigation, redirects with the destination they replaced, Shell navigating and navigated with parameters and the ViewModel, and dialogs opened and answered.",
            recorder.Events,
            ["kind", "source", "method", "to", "from", "outcome", "durationMs", "error"]);
    }

    /// <summary>
    /// When a navigator registered after the plugin replaced its wrapper, the plugin still records Shell's
    /// navigation events, but not the calls or how they ended.
    /// </summary>
    protected override Task StartAsync(IDevFlowExtensionContext context, CancellationToken cancellationToken)
    {
        var navigator = TryGet<INavigator>();
        if (navigator is null or DevFlowNavigator)
            return Task.CompletedTask;

        context.Logger.LogWarning(
            "The app's INavigator ({Implementation}) was registered after AddShinyMauiShellDevFlow, so the plugin only observes its events.",
            navigator.GetType().Name);
        onNavigating = (_, args) => recorder.Navigating(args);
        onNavigated = (_, args) => recorder.Navigated(args);
        navigator.Navigating += onNavigating;
        navigator.Navigated += onNavigated;
        observed = navigator;
        recorder.Publish(new ShellEvent("observing", Detail: Describe.TypeName(navigator.GetType())));
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    protected override Task StopAsync(CancellationToken cancellationToken)
    {
        if (observed is { } navigator)
        {
            navigator.Navigating -= onNavigating;
            navigator.Navigated -= onNavigated;
            observed = null;
        }
        return Task.CompletedTask;
    }

    DevFlowResponse GetStatus()
    {
        var shell = recorder.CurrentShell();
        var page = shell?.CurrentPage;
        var viewModel = page?.BindingContext;
        var pending = recorder.PendingNavigation;
        var navigator = TryGet<INavigator>();

        string? note = null;
        if (navigator is null)
            note = "No INavigator is registered. Call UseShinyShell before AddShinyMauiShellDevFlow.";
        else if (navigator is not DevFlowNavigator)
            note = "The app's INavigator was registered after AddShinyMauiShellDevFlow, so navigator calls and their outcomes are not recorded. Call it after UseShinyShell.";
        else if (shell is null)
            note = "There is no active Shell yet.";

        return DevFlowResponse.Json(new ShellStatus(
            shell is not null,
            shell is null ? null : Describe.TypeName(shell.GetType()),
            shell?.CurrentState?.Location?.ToString(),
            page is null ? null : Describe.TypeName(page.GetType()),
            viewModel is null ? null : Describe.TypeName(viewModel.GetType()),
            pending is not null || recorder.CallsInFlight > 0,
            pending,
            recorder.CallsInFlight,
            recorder.LastNavigated?.To,
            navigator is DevFlowNavigator,
            TryGet<IDialogs>() is DevFlowDialogs,
            recorder.Options.ObserveInterceptors,
            recorder.SimulatingDialogs,
            recorder.PendingDialogs.Count,
            recorder.Events.LastSequence,
            note));
    }

    async Task<DevFlowResponse> Navigate(DevFlowRequest request)
    {
        if (request.GetString("route") is not { } route)
            return DevFlowResponse.Error("route is required");

        var root = request.GetBool("root") || route.StartsWith("//", StringComparison.Ordinal);
        var name = route.TrimStart('/');
        if (name.Length == 0)
            return DevFlowResponse.Error("route is empty");

        List<(string Key, object Value)> args;
        try
        {
            args = Arguments(request, name);
        }
        catch (FormatException ex)
        {
            return DevFlowResponse.Error(ex.Message);
        }

        return await Navigation(n => n.NavigateTo(name, relativeNavigation: !root, args: args)).ConfigureAwait(false);
    }

    /// <summary>Runs a navigation on the main thread, as the plugin's call, and reports where it landed.</summary>
    async Task<DevFlowResponse> Navigation(Func<INavigator, Task<bool>> navigate)
    {
        if (TryGet<INavigator>() is not { } navigator)
            return DevFlowResponse.Error("No INavigator is registered. The app must call UseShinyShell.", 409);

        bool navigated;
        try
        {
            // Marked inside the main thread callback: a platform dispatcher does not carry the caller's
            // async locals, and the wrapper reads the mark when the call starts.
            navigated = await OnMainThread(() =>
            {
                using (recorder.BeginPluginCall())
                    return navigate(navigator);
            }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            return DevFlowResponse.Error($"Navigation failed: {Describe.Error(ex)}", 500);
        }

        var location = await OnMainThread(() => Task.FromResult(recorder.CurrentShell()?.CurrentState?.Location?.ToString())).ConfigureAwait(false);
        return DevFlowResponse.Json(new NavigationResult(
            navigated,
            location,
            navigated ? null : "The navigation was refused by an INavigationInterceptor or the current page's INavigationConfirmation. The navigation stream says which destination was intercepted."));
    }

    DevFlowResponse AnswerDialog(DevFlowRequest request)
    {
        int? id = int.TryParse(request.GetParameter("id"), out var value) ? value : null;
        if (recorder.FindDialog(id) is not { } dialog)
            return DevFlowResponse.Error(id is null ? "No dialog is open." : $"No open dialog with id {id}. Use the dialogs tool to list them.", 404);
        if (!dialog.Simulated)
            return DevFlowResponse.Error("This dialog is shown on screen, not simulated, so the plugin can't answer it. Turn on simulate_dialogs before the app opens it.", 409);

        var accept = request.GetBool("accept", true);
        var button = request.GetString("button");
        string? answer;
        switch (dialog.Kind)
        {
            case nameof(IDialogs.Confirm):
                answer = button ?? (accept ? dialog.Accept : dialog.Cancel);
                if (answer != dialog.Accept && answer != dialog.Cancel)
                    return DevFlowResponse.Error($"'{button}' is not a button of this dialog. Buttons: {string.Join(", ", dialog.Buttons)}");
                break;

            case nameof(IDialogs.Prompt):
                answer = accept ? request.GetParameter("text") ?? string.Empty : null;
                break;

            case nameof(IDialogs.ActionSheet):
                answer = button ?? (accept ? null : dialog.Cancel);
                if (answer is null)
                    return DevFlowResponse.Error($"Pass button with one of: {string.Join(", ", dialog.Buttons)}");
                if (!dialog.Buttons.Contains(answer))
                    return DevFlowResponse.Error($"'{answer}' is not a button of this dialog. Buttons: {string.Join(", ", dialog.Buttons)}");
                break;

            default:
                answer = dialog.Accept;
                break;
        }

        if (!dialog.TryAnswer(answer))
            return DevFlowResponse.Error($"Dialog {dialog.Id} was already answered.", 409);
        return DevFlowResponse.Json(new DialogAnswer(dialog.Id, dialog.Kind, answer));
    }

    /// <summary>Navigation parameters from the args object, typed where the generated route info says how.</summary>
    List<(string Key, object Value)> Arguments(DevFlowRequest request, string route)
    {
        var args = new List<(string Key, object Value)>();
        if (request.BodyJson is not { ValueKind: JsonValueKind.Object } body
            || !body.TryGetProperty("args", out var values)
            || values.ValueKind != JsonValueKind.Object)
            return args;

        // Keyed case-insensitively, so a parameter is passed under the name the ViewModel declares.
        var declared = catalog.Parameters(route);
        foreach (var property in values.EnumerateObject())
        {
            var name = declared.TryGetValue(property.Name, out var parameter) ? parameter.Name : property.Name;
            args.Add((name, Convert(name, property.Value, parameter?.Type)!));
        }
        return args;
    }

    static object? Convert(string name, JsonElement value, string? typeName)
    {
        var type = typeName?.TrimEnd('?').Split('.').Last().ToLowerInvariant();
        var text = value.ValueKind == JsonValueKind.String ? value.GetString()! : value.GetRawText();
        try
        {
            switch (type)
            {
                case "int" or "int32": return int.Parse(text, CultureInfo.InvariantCulture);
                case "long" or "int64": return long.Parse(text, CultureInfo.InvariantCulture);
                case "short" or "int16": return short.Parse(text, CultureInfo.InvariantCulture);
                case "double": return double.Parse(text, CultureInfo.InvariantCulture);
                case "float" or "single": return float.Parse(text, CultureInfo.InvariantCulture);
                case "decimal": return decimal.Parse(text, CultureInfo.InvariantCulture);
                case "bool" or "boolean": return bool.Parse(text);
                case "guid": return Guid.Parse(text);
                case "datetime": return DateTime.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
                case "datetimeoffset": return DateTimeOffset.Parse(text, CultureInfo.InvariantCulture);
                case "string": return text;
            }
        }
        catch (Exception ex) when (ex is FormatException or OverflowException)
        {
            throw new FormatException($"args.{name}: '{text}' is not a valid {typeName}.");
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null => null,
            JsonValueKind.Number when value.TryGetInt32(out var i) => i,
            JsonValueKind.Number when value.TryGetInt64(out var l) => l,
            JsonValueKind.Number => value.GetDouble(),
            _ => value.GetRawText()
        };
    }

    Task<T> OnMainThread<T>(Func<Task<T>> func)
        => TryGet<IMainThread>() is { } mainThread ? mainThread.InvokeOnMainThreadAsync(func) : func();

    Task<DevFlowResponse> OnMainThread(Func<DevFlowResponse> func)
        => OnMainThread(() => Task.FromResult(func()));

    ShinyAppBuilder? AppBuilder() => TryGet<ShinyAppBuilder>();

    T? TryGet<T>() where T : class
    {
        try
        {
            return services.GetService<T>();
        }
        catch (Exception)
        {
            // A registration that fails to construct is reported as missing.
            return null;
        }
    }

    static DevFlowResponse NoShell() => DevFlowResponse.Error("There is no active Shell. The app has not shown its Shell yet, or uses a different main page.", 409);

    static DevFlowResponse DialogsNotWrapped() => DevFlowResponse.Error(
        "The app's IDialogs is not wrapped by the plugin: no IDialogs was registered when AddShinyMauiShellDevFlow ran, or one registered after it replaced the wrapper. Call it after UseShinyShell.",
        409);
}

/// <summary>Result of the <c>status</c> tool.</summary>
/// <param name="ShellActive">True when the app is showing a Shell.</param>
/// <param name="Shell">The Shell type.</param>
/// <param name="Location">Shell's current URI.</param>
/// <param name="CurrentPage">The page showing.</param>
/// <param name="CurrentViewModel">Its ViewModel type.</param>
/// <param name="Navigating">True while a navigation is in progress.</param>
/// <param name="PendingNavigation">The destination Shell is moving to, when it has started and not arrived.</param>
/// <param name="CallsInFlight">INavigator calls that have not returned.</param>
/// <param name="LastNavigatedTo">The destination of the last completed navigation.</param>
/// <param name="NavigatorWrapped">True when the plugin records INavigator calls and their outcomes.</param>
/// <param name="DialogsWrapped">True when the plugin tracks IDialogs and can simulate them.</param>
/// <param name="ObservingInterceptors">True when user-driven navigation and redirects are recorded.</param>
/// <param name="SimulatingDialogs">True while dialogs are simulated.</param>
/// <param name="OpenDialogs">Dialogs open now.</param>
/// <param name="EventsPublished">Sequence of the newest event.</param>
/// <param name="Note">What is missing, when something is.</param>
public sealed record ShellStatus(
    bool ShellActive,
    string? Shell,
    string? Location,
    string? CurrentPage,
    string? CurrentViewModel,
    bool Navigating,
    string? PendingNavigation,
    int CallsInFlight,
    string? LastNavigatedTo,
    bool NavigatorWrapped,
    bool DialogsWrapped,
    bool ObservingInterceptors,
    bool SimulatingDialogs,
    int OpenDialogs,
    long EventsPublished,
    string? Note);

/// <summary>Result of the navigation tools.</summary>
/// <param name="Navigated">False when an interceptor or the page being left refused the navigation.</param>
/// <param name="Location">Shell's URI afterwards.</param>
/// <param name="Note">Why it may not have happened.</param>
public sealed record NavigationResult(bool Navigated, string? Location, string? Note);

/// <summary>Result of the <c>dialogs</c> tool.</summary>
public sealed record DialogList(bool Simulating, bool Wrapped, IReadOnlyList<DialogSummary> Dialogs);

/// <summary>An open dialog.</summary>
/// <param name="Id">Pass to <c>answer_dialog</c>.</param>
/// <param name="Kind"><c>Alert</c>, <c>Confirm</c>, <c>Prompt</c> or <c>ActionSheet</c>.</param>
/// <param name="Title">The title.</param>
/// <param name="Message">The message; for an action sheet, its buttons.</param>
/// <param name="Buttons">Every button, including cancel and destruction.</param>
/// <param name="Simulated">True when it waits for <c>answer_dialog</c> rather than being on screen.</param>
/// <param name="Source"><c>app</c> or <c>plugin</c>.</param>
/// <param name="Opened">When it opened.</param>
public sealed record DialogSummary(int Id, string Kind, string? Title, string Message, IReadOnlyList<string> Buttons, bool Simulated, string Source, DateTimeOffset Opened)
{
    internal static DialogSummary From(PendingDialog d) => new(d.Id, d.Kind, d.Title, d.Message, d.Buttons, d.Simulated, d.Source, d.Opened);
}

/// <summary>Result of the <c>answer_dialog</c> tool.</summary>
public sealed record DialogAnswer(int Id, string Kind, string? Answer);
