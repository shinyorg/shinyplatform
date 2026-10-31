namespace Shiny.Push.MauiDevFlow;

/// <summary>
/// An extra push delegate. Shiny calls every registered <see cref="IPushDelegate"/>, so the app's own
/// delegates still run. It implements no platform delegate interface (such as <c>IApplePushDelegate</c>),
/// so it never decides how a push is presented.
/// </summary>
sealed class DevFlowPushDelegate(PushDevFlowRecorder recorder) : IPushDelegate
{
    public Task OnReceived(PushNotification notification)
    {
        recorder.Notification("received", notification, simulated: false);
        return Task.CompletedTask;
    }

    public Task OnEntry(PushNotification notification)
    {
        recorder.Notification("entry", notification, simulated: false);
        return Task.CompletedTask;
    }

    public Task OnNewToken(string token)
    {
        recorder.Token("newToken", token, simulated: false);
        return Task.CompletedTask;
    }

    public Task OnUnRegistered(string token)
    {
        recorder.Token("unregistered", token, simulated: false);
        return Task.CompletedTask;
    }
}
