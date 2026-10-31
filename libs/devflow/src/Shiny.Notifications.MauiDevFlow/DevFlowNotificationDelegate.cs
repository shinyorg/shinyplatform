namespace Shiny.Notifications.MauiDevFlow;

/// <summary>
/// An extra notification delegate. Shiny calls every registered <see cref="INotificationDelegate"/> when
/// the user taps a notification or one of its actions, so the app's own delegates still run.
/// </summary>
sealed class DevFlowNotificationDelegate(NotificationsDevFlowRecorder recorder) : INotificationDelegate
{
    public Task OnEntry(NotificationResponse response)
    {
        recorder.Entry(response);
        return Task.CompletedTask;
    }
}
