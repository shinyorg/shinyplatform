namespace Shiny.Notifications.MauiDevFlow;

/// <summary>
/// Wraps the app's <see cref="INotificationManager"/> so every notification the app sends or cancels is
/// recorded. Everything else passes straight through.
/// </summary>
/// <remarks>
/// A wrapper hides optional interfaces from <c>is</c> checks. Shiny's only one on the manager is
/// <see cref="ICanManageBadge"/>, which <see cref="FeatureBadges.TrySetBadge"/> tests for, so a manager
/// that supports badges is wrapped by <see cref="RecordingBadgeNotificationManager"/>, which keeps it.
/// Platform lifecycle hooks are registered under their own interfaces and are not affected.
/// </remarks>
public class RecordingNotificationManager : INotificationManager
{
    internal RecordingNotificationManager(INotificationManager inner, NotificationsDevFlowRecorder recorder)
    {
        Inner = inner;
        Recorder = recorder;
    }

    /// <summary>The app's notification manager.</summary>
    public INotificationManager Inner { get; }

    internal NotificationsDevFlowRecorder Recorder { get; }

    internal static RecordingNotificationManager Wrap(INotificationManager inner, NotificationsDevFlowRecorder recorder) => inner switch
    {
        RecordingNotificationManager already => already,
        ICanManageBadge badges => new RecordingBadgeNotificationManager(badges, recorder),
        _ => new RecordingNotificationManager(inner, recorder)
    };

    /// <inheritdoc />
    public async Task Send(Notification notification)
    {
        try
        {
            await Inner.Send(notification).ConfigureAwait(false);
            if (!Recorder.InPluginCall)
                Recorder.Sent("app", notification, null);
        }
        catch (Exception ex)
        {
            if (!Recorder.InPluginCall)
                Recorder.Sent("app", notification, ex);
            throw;
        }
    }

    /// <inheritdoc />
    public async Task Cancel(int id)
    {
        try
        {
            await Inner.Cancel(id).ConfigureAwait(false);
            if (!Recorder.InPluginCall)
                Recorder.Cancelled("app", id, null, null);
        }
        catch (Exception ex)
        {
            if (!Recorder.InPluginCall)
                Recorder.Cancelled("app", id, null, ex);
            throw;
        }
    }

    /// <inheritdoc />
    public async Task Cancel(CancelScope cancelScope = CancelScope.All)
    {
        try
        {
            await Inner.Cancel(cancelScope).ConfigureAwait(false);
            if (!Recorder.InPluginCall)
                Recorder.Cancelled("app", null, cancelScope, null);
        }
        catch (Exception ex)
        {
            if (!Recorder.InPluginCall)
                Recorder.Cancelled("app", null, cancelScope, ex);
            throw;
        }
    }

    /// <inheritdoc />
    public void AddChannel(Channel channel) => Inner.AddChannel(channel);

    /// <inheritdoc />
    public void RemoveChannel(string channelId) => Inner.RemoveChannel(channelId);

    /// <inheritdoc />
    public void ClearChannels() => Inner.ClearChannels();

    /// <inheritdoc />
    public Channel? GetChannel(string channelId) => Inner.GetChannel(channelId);

    /// <inheritdoc />
    public IList<Channel> GetChannels() => Inner.GetChannels();

    /// <inheritdoc />
    public Task<AccessState> GetCurrentAccess(AccessRequestFlags flags = AccessRequestFlags.Notification) => Inner.GetCurrentAccess(flags);

    /// <inheritdoc />
    public Task<AccessState> RequestAccess(AccessRequestFlags flags = AccessRequestFlags.Notification) => Inner.RequestAccess(flags);

    /// <inheritdoc />
    public Task<Notification>? GetNotification(int notificationId) => Inner.GetNotification(notificationId);

    /// <inheritdoc />
    public Task<IList<Notification>> GetPendingNotifications() => Inner.GetPendingNotifications();
}

/// <summary>A <see cref="RecordingNotificationManager"/> for a manager that supports badges, so <c>is ICanManageBadge</c> still holds.</summary>
public sealed class RecordingBadgeNotificationManager : RecordingNotificationManager, ICanManageBadge
{
    readonly ICanManageBadge badges;

    internal RecordingBadgeNotificationManager(ICanManageBadge inner, NotificationsDevFlowRecorder recorder) : base(inner, recorder)
        => badges = inner;

    /// <inheritdoc />
    public async Task SetBadge(int value)
    {
        try
        {
            await badges.SetBadge(value).ConfigureAwait(false);
            if (!Recorder.InPluginCall)
                Recorder.BadgeSet("app", value, null);
        }
        catch (Exception ex)
        {
            if (!Recorder.InPluginCall)
                Recorder.BadgeSet("app", value, ex);
            throw;
        }
    }

    /// <inheritdoc />
    public Task<int> GetBadge() => badges.GetBadge();
}
