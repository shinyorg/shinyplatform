using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.MauiDevFlow;

namespace Shiny.Obd.MauiDevFlow;

/// <summary>
/// Records every command the app sends to the OBD adapter and the adapter's reply. A singleton from app
/// startup, so the connection sequence before the DevFlow agent starts is kept.
/// </summary>
public sealed class ObdDevFlowRecorder
{
    static readonly AsyncLocal<bool> runningTool = new();

    int commands;
    int errors;

    internal ObdDevFlowRecorder(ObdDevFlowOptions options)
    {
        Options = options;
        Events = new DevFlowEventStream<ObdExchangeEvent>(options.Capacity);
    }

    internal ObdDevFlowOptions Options { get; }

    /// <summary>Commands, replies, connects and disconnects, oldest first.</summary>
    public DevFlowEventStream<ObdExchangeEvent> Events { get; }

    /// <summary>The transport the app's commands go through, once it has been created.</summary>
    internal string? Transport { get; set; }

    /// <summary>Why the app's transport could not be created, if it failed.</summary>
    internal string? TransportError { get; set; }

    internal int CommandCount => Volatile.Read(ref commands);

    internal int ErrorCount => Volatile.Read(ref errors);

    internal DateTimeOffset? LastCommandAt { get; private set; }

    /// <summary>Marks commands sent by the plugin's own tools. Dispose to end.</summary>
    internal static IDisposable ToolScope()
    {
        runningTool.Value = true;
        return new ToolScopeEnd();
    }

    internal void Sent(string command, string? response, TimeSpan elapsed, Exception? exception)
    {
        try
        {
            Interlocked.Increment(ref commands);
            if (exception is not null and not OperationCanceledException)
                Interlocked.Increment(ref errors);
            LastCommandAt = DateTimeOffset.UtcNow;

            Events.Publish(new ObdExchangeEvent(
                "command",
                command.TrimEnd('\r', '\n'),
                Cut(response),
                Describe.Milliseconds(elapsed),
                Outcome(response, exception),
                Describe.Error(exception),
                runningTool.Value ? "devflow" : "app"));
        }
        catch
        {
            // A recorder failure must never fail the app's command.
        }
    }

    internal void Lifecycle(string kind, TimeSpan elapsed, Exception? exception)
    {
        try
        {
            if (exception is not null and not OperationCanceledException)
                Interlocked.Increment(ref errors);
            Events.Publish(new ObdExchangeEvent(
                kind,
                null,
                null,
                Describe.Milliseconds(elapsed),
                exception is null ? "ok" : exception is OperationCanceledException ? "cancelled" : "error",
                Describe.Error(exception),
                runningTool.Value ? "devflow" : "app"));
        }
        catch
        {
            // As above.
        }
    }

    internal void Clear()
    {
        Interlocked.Exchange(ref commands, 0);
        Interlocked.Exchange(ref errors, 0);
        Events.Clear();
    }

    // The adapter answers a failed request in-band rather than with an error, so those replies are called out.
    static string Outcome(string? response, Exception? exception)
    {
        if (exception is OperationCanceledException)
            return "cancelled";
        if (exception is not null)
            return "error";
        var text = response?.Trim() ?? "";
        if (text.Length == 0)
            return "empty";
        if (text == "?" || text.EndsWith("\r?", StringComparison.Ordinal) || text.EndsWith("\n?", StringComparison.Ordinal))
            return "unknown_command";
        if (text.Contains("NO DATA", StringComparison.Ordinal))
            return "no_data";
        if (text.Contains("UNABLE TO CONNECT", StringComparison.Ordinal) || text.Contains("BUS INIT: ...ERROR", StringComparison.Ordinal))
            return "bus_error";
        return "ok";
    }

    string? Cut(string? response)
    {
        if (response is null || response.Length <= Options.MaxResponseLength)
            return response;
        return response[..Options.MaxResponseLength] + "…";
    }

    sealed class ToolScopeEnd : IDisposable
    {
        public void Dispose() => runningTool.Value = false;
    }
}

/// <summary>One exchange with the OBD adapter.</summary>
/// <param name="Kind"><c>command</c>, <c>connect</c> or <c>disconnect</c>.</param>
/// <param name="Command">The command sent, without its carriage return, e.g. <c>010C</c> or <c>ATZ</c>.</param>
/// <param name="Response">The adapter's reply, without the prompt.</param>
/// <param name="DurationMs">Time from sending to the complete reply.</param>
/// <param name="Outcome">
/// <c>ok</c>; <c>no_data</c>, <c>unknown_command</c>, <c>bus_error</c> or <c>empty</c> when the adapter answered
/// but not with data; <c>error</c> or <c>cancelled</c> when the transport failed.
/// </param>
/// <param name="Error">The exception, when the transport failed.</param>
/// <param name="Source"><c>app</c>, or <c>devflow</c> for commands sent by the plugin's tools.</param>
public sealed record ObdExchangeEvent(
    string Kind,
    string? Command,
    string? Response,
    double DurationMs,
    string Outcome,
    string? Error,
    string Source);
