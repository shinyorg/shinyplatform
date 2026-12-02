using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.MauiDevFlow;

namespace Shiny.Maui.Shell.MauiDevFlow;

/// <summary>
/// Records navigation and dialogs. A singleton from app startup, so navigation before the DevFlow agent
/// starts is kept. It also holds the dialog simulation switch and the dialogs waiting for an answer.
/// </summary>
public sealed class ShellDevFlowRecorder
{
    // Set while one of the plugin's own tools calls the navigator or dialogs, so events say who started them.
    readonly AsyncLocal<bool> pluginCall = new();

    // A redirect reruns the interceptor chain with the same parameters dictionary, which is what ties a
    // redirect pass to the destination it replaced.
    readonly ConditionalWeakTable<object, string> lastPassUri = new();

    readonly ConcurrentDictionary<int, PendingDialog> dialogs = new();
    readonly Lock gate = new();
    int callsInFlight;
    int nextDialogId;
    volatile bool simulatingDialogs;
    (string To, string Type, long Started)? pendingNavigation;

    internal ShellDevFlowRecorder(ShellDevFlowOptions options)
    {
        Options = options;
        simulatingDialogs = options.SimulateDialogs;
        Events = new DevFlowEventStream<ShellEvent>(options.Capacity);
    }

    internal ShellDevFlowOptions Options { get; }

    /// <summary>Reads the Shell the tools inspect: <see cref="Microsoft.Maui.Controls.Shell.Current"/>, or a Shell a test supplies.</summary>
    internal Func<Microsoft.Maui.Controls.Shell?> CurrentShell { get; set; } = () => Microsoft.Maui.Controls.Shell.Current;

    /// <summary>Navigation, interception and dialog activity, oldest first.</summary>
    public DevFlowEventStream<ShellEvent> Events { get; }

    internal bool SimulatingDialogs
    {
        get => simulatingDialogs;
        set => simulatingDialogs = value;
    }

    internal int CallsInFlight => Volatile.Read(ref callsInFlight);

    /// <summary>The destination of a navigation Shell has started and not finished, if any.</summary>
    internal string? PendingNavigation
    {
        get
        {
            lock (gate)
                return pendingNavigation?.To;
        }
    }

    internal ShellEvent? LastNavigated { get; private set; }

    internal string Source => pluginCall.Value ? "plugin" : "app";

    /// <summary>Marks the calls made until disposal as the plugin's.</summary>
    internal IDisposable BeginPluginCall()
    {
        pluginCall.Value = true;
        return new PluginCallScope(this);
    }

    // ---- INavigator events ----------------------------------------------------------------------------

    internal void Navigating(NavigationEventArgs args) => Safe(() =>
    {
        lock (gate)
            pendingNavigation = (args.ToUri, args.NavigationType.ToString(), Stopwatch.GetTimestamp());

        Events.Publish(new ShellEvent(
            "navigating",
            To: args.ToUri,
            From: args.FromUri,
            NavigationType: args.NavigationType.ToString(),
            ViewModel: TypeOf(args.FromViewModel),
            Parameters: Parameters(args.Parameters)));
    });

    internal void Navigated(NavigatedEventArgs args) => Safe(() =>
    {
        double? duration = null;
        lock (gate)
        {
            if (pendingNavigation is { } pending)
                duration = Describe.Milliseconds(Stopwatch.GetElapsedTime(pending.Started));
            pendingNavigation = null;
        }

        var evt = new ShellEvent(
            "navigated",
            To: args.ToUri,
            NavigationType: args.NavigationType.ToString(),
            ViewModel: TypeOf(args.ToViewModel),
            Parameters: Parameters(args.Parameters),
            DurationMs: duration);
        LastNavigated = evt;
        Events.Publish(evt);
    });

    // ---- the interceptor ------------------------------------------------------------------------------

    internal void Intercepting(string uri, object? viewModel, NavigationContext? context) => Safe(() =>
    {
        string? replaced = null;
        if (context is not null)
        {
            if (context.RedirectCount > 0)
                lastPassUri.TryGetValue(context.Parameters, out replaced);
            lastPassUri.AddOrUpdate(context.Parameters, uri);
        }

        var redirected = context?.RedirectCount > 0;
        Events.Publish(new ShellEvent(
            redirected ? "redirected" : "intercepting",
            To: uri,
            From: context?.FromUri,
            NavigationType: context?.NavigationType.ToString(),
            ViewModel: TypeOf(viewModel),
            Parameters: context is null ? null : Parameters(context.Parameters),
            RedirectCount: context?.RedirectCount,
            RedirectedFrom: replaced));
    });

    // ---- INavigator calls -----------------------------------------------------------------------------

    /// <summary>Records one navigator call: when it starts, and how it ended.</summary>
    internal async Task<T> Track<T>(string method, string? route, IEnumerable<(string Key, object Value)>? args, Func<Task<T>> call, Func<T, string> outcome)
    {
        var source = Source;
        var started = Stopwatch.GetTimestamp();
        Interlocked.Increment(ref callsInFlight);
        Safe(() => Events.Publish(new ShellEvent(
            "call",
            source,
            method,
            To: route,
            Parameters: args is null ? null : Parameters(args))));

        try
        {
            var result = await call().ConfigureAwait(false);
            Completed(source, method, route, started, Safe(() => outcome(result), "ok"), null);
            return result;
        }
        catch (Exception ex)
        {
            Completed(source, method, route, started, ex is OperationCanceledException ? "aborted" : "error", ex);
            throw;
        }
        finally
        {
            Interlocked.Decrement(ref callsInFlight);
        }
    }

    void Completed(string source, string method, string? route, long started, string outcome, Exception? error) => Safe(() =>
    {
        // A failed navigation never raises Navigated, so it isn't pending any more either.
        if (error is not null)
        {
            lock (gate)
                pendingNavigation = null;
        }

        Events.Publish(new ShellEvent(
            "completed",
            source,
            method,
            To: route,
            Outcome: outcome,
            DurationMs: Describe.Milliseconds(Stopwatch.GetElapsedTime(started)),
            Error: error is OperationCanceledException ? null : Describe.Error(error)));
    });

    // ---- dialogs --------------------------------------------------------------------------------------

    internal PendingDialog OpenDialog(string kind, string? title, string message, IReadOnlyList<string> buttons, string? accept, string? cancel, string? destruction)
    {
        var dialog = new PendingDialog(
            Interlocked.Increment(ref nextDialogId),
            kind,
            Truncate(title),
            Truncate(message) ?? string.Empty,
            buttons,
            accept,
            cancel,
            destruction,
            simulatingDialogs,
            Source,
            DateTimeOffset.UtcNow);
        dialogs[dialog.Id] = dialog;

        Safe(() => Events.Publish(new ShellEvent(
            "dialog",
            dialog.Source,
            kind,
            Detail: Options.CaptureParameters ? DialogText(dialog) : null,
            Outcome: dialog.Simulated ? "simulated" : "shown",
            DialogId: dialog.Id)));
        return dialog;
    }

    internal void CloseDialog(PendingDialog dialog, string? answer, Exception? error) => Safe(() =>
    {
        dialogs.TryRemove(dialog.Id, out _);
        Events.Publish(new ShellEvent(
            "dialog_closed",
            dialog.Source,
            dialog.Kind,
            Detail: Options.CaptureParameters ? Truncate(answer) : null,
            Outcome: error is null ? "answered" : error is OperationCanceledException ? "cancelled" : "error",
            DurationMs: Describe.Milliseconds(DateTimeOffset.UtcNow - dialog.Opened),
            Error: error is OperationCanceledException ? null : Describe.Error(error),
            DialogId: dialog.Id));
    });

    internal IReadOnlyList<PendingDialog> PendingDialogs => dialogs.Values.OrderBy(d => d.Id).ToList();

    internal PendingDialog? FindDialog(int? id)
        => id is { } value
            ? dialogs.GetValueOrDefault(value)
            : dialogs.Values.OrderBy(d => d.Id).FirstOrDefault();

    // ---- other ----------------------------------------------------------------------------------------

    internal void Publish(ShellEvent evt) => Safe(() => Events.Publish(evt));

    internal void Clear()
    {
        Events.Clear();
        LastNavigated = null;
    }

    internal string? Truncate(string? text)
        => text is null || text.Length <= Options.MaxValueLength ? text : text[..Options.MaxValueLength] + "…";

    internal string? Parameters(IEnumerable<KeyValuePair<string, object>> parameters)
        => Parameters(parameters.Select(p => (p.Key, p.Value)));

    internal string? Parameters(IEnumerable<(string Key, object Value)> parameters)
    {
        if (!Options.CaptureParameters)
            return null;

        var values = new Dictionary<string, string?>();
        foreach (var (key, value) in parameters)
            values[key] = ValueText.Of(value, Options.MaxValueLength);
        return values.Count == 0 ? null : Describe.Json(values, Options.MaxValueLength * 4);
    }

    static string? DialogText(PendingDialog dialog)
        => dialog.Title is null ? dialog.Message : $"{dialog.Title}: {dialog.Message}";

    static string? TypeOf(object? value) => value is null ? null : Describe.TypeName(value.GetType());

    // A recorder failure must never break the app's navigation.
    static void Safe(Action action)
    {
        try
        {
            action();
        }
        catch (Exception)
        {
        }
    }

    static T Safe<T>(Func<T> func, T fallback)
    {
        try
        {
            return func();
        }
        catch (Exception)
        {
            return fallback;
        }
    }

    sealed class PluginCallScope(ShellDevFlowRecorder recorder) : IDisposable
    {
        public void Dispose() => recorder.pluginCall.Value = false;
    }
}

/// <summary>A dialog the app has open, from <see cref="IDialogs"/>.</summary>
sealed class PendingDialog(
    int id,
    string kind,
    string? title,
    string message,
    IReadOnlyList<string> buttons,
    string? accept,
    string? cancel,
    string? destruction,
    bool simulated,
    string source,
    DateTimeOffset opened)
{
    readonly TaskCompletionSource<string?> answer = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public int Id { get; } = id;
    public string Kind { get; } = kind;
    public string? Title { get; } = title;
    public string Message { get; } = message;
    public IReadOnlyList<string> Buttons { get; } = buttons;
    public string? Accept { get; } = accept;
    public string? Cancel { get; } = cancel;
    public string? Destruction { get; } = destruction;
    public bool Simulated { get; } = simulated;
    public string Source { get; } = source;
    public DateTimeOffset Opened { get; } = opened;

    /// <summary>Completes when the <c>answer_dialog</c> tool answers a simulated dialog.</summary>
    public Task<string?> Answer => answer.Task;

    public bool TryAnswer(string? value) => answer.TrySetResult(value);
}

/// <summary>One entry in the <c>navigation</c> stream.</summary>
/// <param name="Kind">
/// <c>navigating</c> and <c>navigated</c> (Shiny raised its <see cref="INavigator"/> events; Shell is moving
/// or has arrived), <c>intercepting</c> (a navigation reached the interceptor chain, including ones the user
/// started with a tab, flyout or back button), <c>redirected</c> (an interceptor sent it somewhere else),
/// <c>call</c> and <c>completed</c> (a call on <see cref="INavigator"/> and how it ended), <c>dialog</c> and
/// <c>dialog_closed</c> (<see cref="IDialogs"/>), <c>badge</c>, or <c>observing</c> when the plugin could only
/// subscribe to a navigator registered after it.
/// </param>
/// <param name="Source"><c>app</c> for the app's own calls, <c>plugin</c> for this plugin's tools.</param>
/// <param name="Method">The <see cref="INavigator"/> or <see cref="IDialogs"/> method.</param>
/// <param name="To">The destination route or URI.</param>
/// <param name="From">Where Shell was when the navigation started.</param>
/// <param name="NavigationType"><c>Push</c>, <c>SetRoot</c>, <c>GoBack</c>, <c>PopToRoot</c> or <c>SwitchShell</c>.</param>
/// <param name="ViewModel">
/// For <c>navigated</c>, the ViewModel bound to the new page; for <c>navigating</c>, the ViewModel of the page
/// being left; for <c>intercepting</c>, the destination ViewModel when Shiny built one.
/// </param>
/// <param name="Parameters">Navigation parameters as JSON, when capture is on.</param>
/// <param name="RedirectCount">For interception, 0 for the original destination and 1 or more after a redirect.</param>
/// <param name="RedirectedFrom">For <c>redirected</c>, the destination the interceptor replaced.</param>
/// <param name="Outcome">
/// For <c>completed</c>: <c>ok</c>, <c>cancelled</c> (an interceptor or <c>INavigationConfirmation</c> said no),
/// <c>error</c> or <c>aborted</c> (the caller's token). For dialogs: <c>shown</c>, <c>simulated</c>, <c>answered</c>.
/// </param>
/// <param name="DurationMs">For <c>completed</c>, <c>navigated</c> and <c>dialog_closed</c>, how long it took.</param>
/// <param name="Error">The exception, when the call failed.</param>
/// <param name="Detail">Dialog text or answer, the dialog result, or a badge value.</param>
/// <param name="DialogId">The id to pass to <c>answer_dialog</c>.</param>
public sealed record ShellEvent(
    string Kind,
    string? Source = null,
    string? Method = null,
    string? To = null,
    string? From = null,
    string? NavigationType = null,
    string? ViewModel = null,
    string? Parameters = null,
    int? RedirectCount = null,
    string? RedirectedFrom = null,
    string? Outcome = null,
    double? DurationMs = null,
    string? Error = null,
    string? Detail = null,
    int? DialogId = null);
