using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.MauiDevFlow;

namespace Shiny.Notifications.MauiDevFlow;

/// <summary>
/// DevFlow plugin for Shiny.Notifications. Registered by
/// <see cref="NotificationsDevFlowServiceCollectionExtensions.AddShinyNotificationsDevFlow"/>.
/// </summary>
public sealed class NotificationsDevFlowExtension(NotificationsDevFlowRecorder recorder, IServiceProvider services)
    : DevFlowExtension(
        ExtensionNamespace,
        "Shiny.Notifications: permission, badge, pending notifications and channels; sending and cancelling test notifications; and a feed of every notification the app sends or cancels and every tap.")
{
    /// <summary>The DevFlow namespace the plugin is served under.</summary>
    public const string ExtensionNamespace = "org.shiny.notifications";

    const string Category = "notifications";

    /// <summary>Tools are published to MCP as <c>ext_notifications_*</c>.</summary>
    public override string? ToolPrefix => "notifications";

    /// <inheritdoc />
    protected override void Configure(IDevFlowExtensionBuilder builder)
    {
        builder.MapTool(
            "status",
            "Notification permission (checked, never requested), the app icon badge when the platform supports it, how many notifications are pending, how many channels exist, the app's notification delegates, and whether the app's own sends are being recorded.",
            "GET",
            "/status",
            async _ => DevFlowResponse.Json(await GetStatusAsync().ConfigureAwait(false)),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "pending",
            "Notifications scheduled but not yet shown: id, title, message, channel, scheduled date, repeat interval or geofence, badge and payload.",
            "GET",
            "/pending",
            async request =>
            {
                if (Manager is not { } manager)
                    return NotRegistered();

                var contains = request.GetString("contains");
                var channel = request.GetString("channel");
                var pending = await manager.GetPendingNotifications().ConfigureAwait(false);
                return DevFlowResponse.Json(pending
                    .Where(n => n.Title.Matches(contains) || n.Message.Matches(contains))
                    .Where(n => channel is null || string.Equals(n.Channel, channel, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(n => n.ScheduleDate ?? DateTimeOffset.MaxValue)
                    .Select(PendingNotification.From)
                    .ToList());
            },
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "contains": { "type": "string", "description": "Only notifications whose title or message contains this text." },
                    "channel": { "type": "string", "description": "Only notifications on this channel." }
                  }
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "channels",
            "Notification channels the app created: identifier, description, importance, sound and actions.",
            "GET",
            "/channels",
            _ => Task.FromResult(Manager is { } manager
                ? DevFlowResponse.Json(manager.GetChannels().Select(ChannelInfo.From).ToList())
                : NotRegistered()),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "send_test",
            "Sends a notification through the app's notification manager, now or after a delay, and returns the id Shiny assigned. Permission must already be granted; this tool does not request it.",
            "POST",
            "/send-test",
            SendTestAsync,
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "title": { "type": "string", "description": "Defaults to \"DevFlow test\"." },
                    "message": { "type": "string", "description": "Defaults to \"Sent from DevFlow\"." },
                    "channel": { "type": "string", "description": "A channel identifier from the channels tool. Omit for the default channel." },
                    "delaySeconds": { "type": "integer", "minimum": 0, "description": "Schedule it this many seconds from now instead of showing it immediately." },
                    "payload": { "type": "object", "additionalProperties": { "type": "string" }, "description": "Payload delivered back to the app's delegate when the notification is tapped." }
                  }
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "cancel",
            "Cancels one notification by id, or a whole scope: all, pending (scheduled but not shown) or displayed.",
            "POST",
            "/cancel",
            CancelAsync,
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "id": { "type": "integer", "description": "The notification id, from the pending tool or the events stream." },
                    "scope": { "type": "string", "enum": ["all", "pending", "displayed"], "description": "Cancel a whole scope instead of one id." }
                  }
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "set_badge",
            "Sets the app icon badge. 0 clears it. Fails on platforms whose notification manager has no badge support.",
            "POST",
            "/set-badge",
            SetBadgeAsync,
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "value": { "type": "integer", "minimum": 0 }
                  },
                  "required": ["value"]
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "clear",
            "Empties the plugin's event feed. Notifications are not affected.",
            "POST",
            "/clear",
            _ =>
            {
                recorder.Clear();
                return Task.FromResult(DevFlowResponse.Ok("Cleared"));
            },
            annotations: Tool.Housekeeping(Category));

        builder.MapStream(
            "events",
            "Notifications sent and cancelled by the app (source app) and by this plugin (source plugin), badge changes, and taps and actions delivered to the app's notification delegates (kind entry, source user).",
            recorder.Events,
            ["kind", "source", "id", "title", "channel", "action", "error"]);
    }

    INotificationManager? Manager => services.GetService<INotificationManager>();

    internal async Task<NotificationsStatus> GetStatusAsync()
    {
        var manager = Manager;
        var errors = new List<string>();
        AccessState? access = null;
        bool? badgeSupported = null;
        int? badge = null;
        int? pending = null;
        int? channels = null;

        if (manager is not null)
        {
            try
            {
                access = await manager.GetCurrentAccess(AccessRequestFlags.Notification).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                errors.Add($"access: {Describe.Error(ex)}");
            }
            try
            {
                var (supported, value) = await manager.TryGetBadge().ConfigureAwait(false);
                badgeSupported = supported;
                badge = value;
            }
            catch (Exception ex)
            {
                errors.Add($"badge: {Describe.Error(ex)}");
            }
            try
            {
                pending = (await manager.GetPendingNotifications().ConfigureAwait(false)).Count;
            }
            catch (Exception ex)
            {
                errors.Add($"pending: {Describe.Error(ex)}");
            }
            try
            {
                channels = manager.GetChannels().Count;
            }
            catch (Exception ex)
            {
                errors.Add($"channels: {Describe.Error(ex)}");
            }
        }

        return new NotificationsStatus(
            manager is not null,
            manager is null ? null : Describe.TypeName(((manager as RecordingNotificationManager)?.Inner ?? manager).GetType()),
            manager is RecordingNotificationManager,
            access,
            badgeSupported,
            badge,
            pending,
            channels,
            AppDelegates(),
            recorder.Events.LastSequence,
            errors);
    }

    /// <summary>The app's own delegates, which receive taps. Shiny resolves them the same way.</summary>
    IReadOnlyList<string> AppDelegates() => services
        .GetServices<INotificationDelegate>()
        .Where(d => d is not DevFlowNotificationDelegate)
        .Select(d => Describe.TypeName(d.GetType()))
        .ToList();

    async Task<DevFlowResponse> SendTestAsync(DevFlowRequest request)
    {
        if (Manager is not { } manager)
            return NotRegistered();

        var delay = request.GetInt("delaySeconds", 0);
        var notification = new Notification
        {
            Title = request.GetString("title") ?? "DevFlow test",
            Message = request.GetString("message") ?? "Sent from DevFlow",
            Channel = request.GetString("channel"),
            ScheduleDate = delay > 0 ? DateTimeOffset.Now.AddSeconds(delay) : null,
            Payload = ReadStringMap(request, "payload")
        };

        try
        {
            using (recorder.BeginPluginCall())
                await manager.Send(notification).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            recorder.Sent("plugin", notification, ex);
            return DevFlowResponse.Error($"Send failed: {Describe.Error(ex)}", 500);
        }
        return DevFlowResponse.Json(recorder.Sent("plugin", notification, null));
    }

    async Task<DevFlowResponse> CancelAsync(DevFlowRequest request)
    {
        if (Manager is not { } manager)
            return NotRegistered();

        int? id = int.TryParse(request.GetParameter("id"), out var value) ? value : null;
        var scopeName = request.GetString("scope");
        CancelScope? scope = scopeName?.ToLowerInvariant() switch
        {
            null => null,
            "all" => CancelScope.All,
            "pending" => CancelScope.Pending,
            "displayed" => CancelScope.DisplayedOnly,
            _ => null
        };
        if (scopeName is not null && scope is null)
            return DevFlowResponse.Error($"Unknown scope '{scopeName}'. Use all, pending or displayed.");
        if (id is null == scope is null)
            return DevFlowResponse.Error("Pass either 'id' or 'scope'.");

        try
        {
            using (recorder.BeginPluginCall())
            {
                if (id is { } one)
                    await manager.Cancel(one).ConfigureAwait(false);
                else
                    await manager.Cancel(scope!.Value).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            recorder.Cancelled("plugin", id, scope, ex);
            return DevFlowResponse.Error($"Cancel failed: {Describe.Error(ex)}", 500);
        }
        return DevFlowResponse.Json(recorder.Cancelled("plugin", id, scope, null));
    }

    async Task<DevFlowResponse> SetBadgeAsync(DevFlowRequest request)
    {
        if (Manager is not { } manager)
            return NotRegistered();

        var value = request.GetInt("value", -1);
        if (value < 0)
            return DevFlowResponse.Error("Pass a 'value' of 0 or more.");

        bool supported;
        try
        {
            using (recorder.BeginPluginCall())
                supported = await manager.TrySetBadge(value).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            recorder.BadgeSet("plugin", value, ex);
            return DevFlowResponse.Error($"Setting the badge failed: {Describe.Error(ex)}", 500);
        }

        if (!supported)
            return DevFlowResponse.Error("The app's notification manager does not support badges on this platform.", 409);
        return DevFlowResponse.Json(recorder.BadgeSet("plugin", value, null));
    }

    /// <summary>A JSON object parameter read as string pairs. Non-string values keep their JSON text.</summary>
    static Dictionary<string, string> ReadStringMap(DevFlowRequest request, string name)
    {
        var map = new Dictionary<string, string>();
        if (request.BodyJson is not { ValueKind: JsonValueKind.Object } body)
            return map;

        foreach (var property in body.EnumerateObject())
        {
            if (!string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase) || property.Value.ValueKind != JsonValueKind.Object)
                continue;

            foreach (var entry in property.Value.EnumerateObject())
                map[entry.Name] = entry.Value.ValueKind == JsonValueKind.String ? entry.Value.GetString()! : entry.Value.GetRawText();
        }
        return map;
    }

    static DevFlowResponse NotRegistered()
        => DevFlowResponse.Error("Shiny.Notifications is not registered in the app. Call services.AddNotifications().", 409);
}

/// <summary>Result of the <c>status</c> tool.</summary>
/// <param name="ManagerRegistered">True when the app registered an <see cref="INotificationManager"/>.</param>
/// <param name="Manager">The app's notification manager type.</param>
/// <param name="AppCallsRecorded">
/// True when the manager is wrapped, so the app's own sends and cancels appear in the feed. False when
/// <c>AddShinyNotificationsDevFlow</c> ran before <c>AddNotifications</c>.
/// </param>
/// <param name="Access">Notification permission, as Shiny reports it.</param>
/// <param name="BadgeSupported">Whether the platform's manager can read and set the badge.</param>
/// <param name="Badge">The current badge, when supported.</param>
/// <param name="Pending">How many notifications are scheduled but not yet shown.</param>
/// <param name="Channels">How many channels exist.</param>
/// <param name="AppDelegates">The app's notification delegates, which receive taps.</param>
/// <param name="EventsPublished">Sequence number of the last event.</param>
/// <param name="Errors">Anything that could not be read.</param>
public sealed record NotificationsStatus(
    bool ManagerRegistered,
    string? Manager,
    bool AppCallsRecorded,
    AccessState? Access,
    bool? BadgeSupported,
    int? Badge,
    int? Pending,
    int? Channels,
    IReadOnlyList<string> AppDelegates,
    long EventsPublished,
    IReadOnlyList<string> Errors);

/// <summary>A notification from the <c>pending</c> tool.</summary>
public sealed record PendingNotification(
    int Id,
    string? Title,
    string? Message,
    string? Channel,
    DateTimeOffset? ScheduleDate,
    NotificationRepeat? Repeat,
    NotificationGeofence? Geofence,
    int? BadgeCount,
    string? Thread,
    string? ImageUri,
    IDictionary<string, string>? Payload)
{
    internal static PendingNotification From(Notification n) => new(
        n.Id,
        n.Title,
        n.Message,
        n.Channel,
        n.ScheduleDate,
        n.RepeatInterval is { } repeat ? new NotificationRepeat(repeat.Interval, repeat.TimeOfDay, repeat.DayOfWeek) : null,
        n.Geofence is { } geofence
            ? new NotificationGeofence(geofence.Center?.Latitude, geofence.Center?.Longitude, geofence.Radius?.TotalMeters, geofence.Repeat)
            : null,
        n.BadgeCount,
        n.Thread,
        n.ImageUri,
        n.Payload is { Count: > 0 } payload ? payload : null);
}

/// <summary>A repeating trigger: every <paramref name="Interval"/>, or daily or weekly at <paramref name="TimeOfDay"/>.</summary>
public sealed record NotificationRepeat(TimeSpan? Interval, TimeSpan? TimeOfDay, DayOfWeek? DayOfWeek);

/// <summary>A geofence trigger.</summary>
public sealed record NotificationGeofence(double? Latitude, double? Longitude, double? RadiusMeters, bool Repeat);

/// <summary>A channel from the <c>channels</c> tool.</summary>
public sealed record ChannelInfo(
    string Identifier,
    string? Description,
    ChannelImportance Importance,
    ChannelSound Sound,
    string? CustomSoundPath,
    IReadOnlyList<ChannelActionInfo> Actions)
{
    internal static ChannelInfo From(Channel c) => new(
        c.Identifier,
        c.Description,
        c.Importance,
        c.Sound,
        c.CustomSoundPath,
        (c.Actions ?? []).Select(a => new ChannelActionInfo(a.Identifier, a.Title, a.ActionType, a.RequiresUnlock)).ToList());
}

/// <summary>An action button on a channel.</summary>
public sealed record ChannelActionInfo(string Identifier, string? Title, ChannelActionType ActionType, bool RequiresUnlock);
