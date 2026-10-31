using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.MauiDevFlow;

namespace Shiny.Notifications.MauiDevFlow;

/// <summary>
/// Records notifications sent and cancelled through <see cref="INotificationManager"/>, and taps
/// delivered to the app's <see cref="INotificationDelegate"/>s. A singleton from app startup, so activity
/// before the DevFlow agent starts is kept.
/// </summary>
public sealed class NotificationsDevFlowRecorder
{
    // Set while one of the plugin's own tools calls the manager, so the decorator doesn't record the call
    // a second time as the app's.
    readonly AsyncLocal<bool> pluginCall = new();

    internal NotificationsDevFlowRecorder(NotificationsDevFlowOptions options)
    {
        Options = options;
        Events = new DevFlowEventStream<NotificationEvent>(options.Capacity);
    }

    internal NotificationsDevFlowOptions Options { get; }

    /// <summary>Every send, cancel, badge change and tap, oldest first.</summary>
    public DevFlowEventStream<NotificationEvent> Events { get; }

    /// <summary>True when the app's <see cref="INotificationManager"/> was wrapped, so its own calls are recorded.</summary>
    internal bool RecordsAppCalls { get; set; }

    internal bool InPluginCall => pluginCall.Value;

    /// <summary>Marks the calls made until disposal as the plugin's.</summary>
    internal IDisposable BeginPluginCall()
    {
        pluginCall.Value = true;
        return new PluginCallScope(this);
    }

    internal NotificationEvent Sent(string source, Notification notification, Exception? error)
        => Publish(new NotificationEvent(
            "sent",
            source,
            notification.Id == 0 ? null : notification.Id,
            notification.Title,
            notification.Message,
            notification.Channel,
            notification.ScheduleDate,
            Action: null,
            Text: null,
            Value: null,
            Payload(notification),
            Describe.Error(error)));

    internal NotificationEvent Cancelled(string source, int? id, CancelScope? scope, Exception? error)
        => Publish(new NotificationEvent(
            "cancelled",
            source,
            id,
            Title: null,
            Message: null,
            Channel: null,
            ScheduleDate: null,
            Action: null,
            Text: null,
            Value: scope?.ToString(),
            Payload: null,
            Describe.Error(error)));

    internal NotificationEvent BadgeSet(string source, int value, Exception? error)
        => Publish(new NotificationEvent(
            "badge",
            source,
            Id: null,
            Title: null,
            Message: null,
            Channel: null,
            ScheduleDate: null,
            Action: null,
            Text: null,
            Value: value.ToString(System.Globalization.CultureInfo.InvariantCulture),
            Payload: null,
            Describe.Error(error)));

    internal void Entry(NotificationResponse response)
    {
        var notification = response.Notification;
        Publish(new NotificationEvent(
            "entry",
            "user",
            notification?.Id,
            notification?.Title,
            notification?.Message,
            notification?.Channel,
            notification?.ScheduleDate,
            response.ActionIdentifier,
            response.Text,
            Value: null,
            notification is null ? null : Payload(notification),
            Error: null));
    }

    internal void Clear() => Events.Clear();

    NotificationEvent Publish(NotificationEvent evt)
    {
        Events.Publish(evt);
        return evt;
    }

    string? Payload(Notification notification)
        => Options.CapturePayloads && notification.Payload is { Count: > 0 } payload
            ? Describe.Json(payload, Options.MaxPayloadLength)
            : null;

    sealed class PluginCallScope(NotificationsDevFlowRecorder recorder) : IDisposable
    {
        public void Dispose() => recorder.pluginCall.Value = false;
    }
}

/// <summary>One entry in the <c>events</c> stream.</summary>
/// <param name="Kind"><c>sent</c>, <c>cancelled</c>, <c>badge</c> or <c>entry</c> (a tap or action on a notification).</param>
/// <param name="Source"><c>app</c> for the app's own calls, <c>plugin</c> for this plugin's tools, <c>user</c> for taps.</param>
/// <param name="Id">The notification id. For sends, the id Shiny assigned.</param>
/// <param name="Title">The notification title.</param>
/// <param name="Message">The notification message.</param>
/// <param name="Channel">The notification channel.</param>
/// <param name="ScheduleDate">When a scheduled notification is due.</param>
/// <param name="Action">For taps, the action identifier; null or empty for a plain tap.</param>
/// <param name="Text">For text-reply actions, what the user typed.</param>
/// <param name="Value">For <c>cancelled</c>, the cancel scope when no id was given; for <c>badge</c>, the new value.</param>
/// <param name="Payload">The payload as JSON, when capture is on.</param>
/// <param name="Error">The exception, when the call failed.</param>
public sealed record NotificationEvent(
    string Kind,
    string Source,
    int? Id,
    string? Title,
    string? Message,
    string? Channel,
    DateTimeOffset? ScheduleDate,
    string? Action,
    string? Text,
    string? Value,
    string? Payload,
    string? Error);
