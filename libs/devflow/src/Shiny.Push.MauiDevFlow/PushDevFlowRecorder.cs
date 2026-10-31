using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.MauiDevFlow;

namespace Shiny.Push.MauiDevFlow;

/// <summary>
/// Records what Shiny delivers to the app's <see cref="IPushDelegate"/>s, and the plugin's simulations.
/// A singleton from app startup, so pushes received before the DevFlow agent starts are kept.
/// </summary>
public sealed class PushDevFlowRecorder
{
    internal PushDevFlowRecorder(PushDevFlowOptions options)
    {
        Options = options;
        Events = new DevFlowEventStream<PushEvent>(options.Capacity);
    }

    internal PushDevFlowOptions Options { get; }

    /// <summary>Every push, tap, token change and unregistration, oldest first.</summary>
    public DevFlowEventStream<PushEvent> Events { get; }

    internal PushEvent Notification(string kind, PushNotification push, bool simulated, IReadOnlyList<DelegateCall>? calls = null)
        => Publish(new PushEvent(
            kind,
            simulated,
            push.Notification?.Title,
            push.Notification?.Message,
            push.Notification?.ImageUri,
            Token: null,
            Options.CaptureData && push.Data is { Count: > 0 } data ? Describe.Json(data, Options.MaxDataLength) : null,
            calls?.Select(c => c.Delegate).ToList(),
            Errors(calls)));

    internal PushEvent Token(string kind, string? token, bool simulated, IReadOnlyList<DelegateCall>? calls = null)
        => Publish(new PushEvent(
            kind,
            simulated,
            Title: null,
            Message: null,
            ImageUri: null,
            token,
            Data: null,
            calls?.Select(c => c.Delegate).ToList(),
            Errors(calls)));

    internal void Clear() => Events.Clear();

    PushEvent Publish(PushEvent evt)
    {
        Events.Publish(evt);
        return evt;
    }

    static string? Errors(IReadOnlyList<DelegateCall>? calls)
        => calls?.Where(c => c.Error is not null).Select(c => $"{c.Delegate}: {c.Error}").ToList() is { Count: > 0 } errors
            ? string.Join("; ", errors)
            : null;
}

/// <summary>One entry in the <c>events</c> stream.</summary>
/// <param name="Kind"><c>received</c>, <c>entry</c> (the user tapped the notification), <c>newToken</c> or <c>unregistered</c>.</param>
/// <param name="Simulated">True for events the plugin's simulate tools produced.</param>
/// <param name="Title">The notification title, when the push had one.</param>
/// <param name="Message">The notification message, when the push had one.</param>
/// <param name="ImageUri">The notification image, when the push had one.</param>
/// <param name="Token">For <c>newToken</c> and <c>unregistered</c>, the registration token.</param>
/// <param name="Data">The push data as JSON, when capture is on.</param>
/// <param name="Delegates">For simulated events, the app delegates that were called.</param>
/// <param name="Error">For simulated events, the delegates that threw and why.</param>
public sealed record PushEvent(
    string Kind,
    bool Simulated,
    string? Title,
    string? Message,
    string? ImageUri,
    string? Token,
    string? Data,
    IReadOnlyList<string>? Delegates,
    string? Error);

/// <summary>One app delegate called by a simulation.</summary>
/// <param name="Delegate">The delegate type.</param>
/// <param name="Method">The <see cref="IPushDelegate"/> method called.</param>
/// <param name="Error">The exception it threw, if any.</param>
public sealed record DelegateCall(string Delegate, string Method, string? Error);
