using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Shiny.Infrastructure;


/// <summary>
/// Turns <see cref="INavigationObserver"/> and <see cref="IDialogObserver"/> callbacks into spans on
/// <see cref="NavigationTelemetry.Source"/> and histograms on <see cref="NavigationTelemetry.Meter"/>.
/// </summary>
/// <remarks>
/// Spans are created when the navigation finishes, back-dated to when it started. Starting one in
/// <see cref="INavigationObserver.OnNavigationStarted"/> would make it <see cref="Activity.Current"/> for whatever code
/// happened to run next on that thread - parenting unrelated work under a navigation.
/// </remarks>
public sealed class NavigationTelemetryObserver : INavigationObserver, IDialogObserver
{
    readonly ActivitySource source;
    readonly Histogram<double> navigationDuration;
    readonly Histogram<double> dialogDuration;


    public NavigationTelemetryObserver() : this(NavigationTelemetry.Source, NavigationTelemetry.Meter) { }


    internal NavigationTelemetryObserver(ActivitySource source, Meter meter)
    {
        this.source = source;
        this.navigationDuration = meter.CreateHistogram<double>(
            NavigationTelemetry.NavigationDuration,
            "s",
            "How long each navigation took, interceptors included"
        );
        this.dialogDuration = meter.CreateHistogram<double>(
            NavigationTelemetry.DialogDuration,
            "s",
            "How long each ShowDialog dialog stayed open"
        );
    }


    public void OnNavigationFinished(NavigationFinished navigation)
    {
        var started = navigation.Navigation;
        var route = GetRoute(navigation);
        var outcome = ToTag(navigation.Outcome);

        if (this.navigationDuration.Enabled)
        {
            this.navigationDuration.Record(
                navigation.Duration.TotalSeconds,
                new KeyValuePair<string, object?>(NavigationTelemetry.RouteTag, route),
                new KeyValuePair<string, object?>(NavigationTelemetry.SourceTag, ToTag(started.Source)),
                new KeyValuePair<string, object?>(NavigationTelemetry.TypeTag, ToTag(started.NavigationType)),
                new KeyValuePair<string, object?>(NavigationTelemetry.OutcomeTag, outcome)
            );
        }

        if (!this.source.HasListeners())
            return;

        var activity = this.StartBackdated("navigate " + route, started.StartedAt);
        if (activity == null)
            return;

        activity.SetTag(NavigationTelemetry.RouteTag, route);
        activity.SetTag(NavigationTelemetry.SourceTag, ToTag(started.Source));
        activity.SetTag(NavigationTelemetry.TypeTag, ToTag(started.NavigationType));
        activity.SetTag(NavigationTelemetry.DirectionTag, started.Direction.ToString().ToLowerInvariant());
        activity.SetTag(NavigationTelemetry.OutcomeTag, outcome);
        activity.SetTag(NavigationTelemetry.UriTag, StripQuery(navigation.Uri));

        if (started.FromUri != null)
            activity.SetTag(NavigationTelemetry.FromTag, StripQuery(started.FromUri));

        if (started.ShellSource != null)
            activity.SetTag(NavigationTelemetry.ShellSourceTag, started.ShellSource.Value.ToString());

        if (navigation.Redirects.Count > 0)
            activity.SetTag(NavigationTelemetry.RedirectsTag, navigation.Redirects.Count);

        if (navigation.CancelledBy != null)
            activity.SetTag(NavigationTelemetry.CancelledByTag, navigation.CancelledBy.GetType().Name);

        if (navigation.Exception != null)
        {
            activity.SetStatus(ActivityStatusCode.Error, navigation.Exception.Message);
            activity.AddException(navigation.Exception);
        }

        Finish(activity, started.StartedAt, navigation.Duration);
    }


    public void OnDialogClosed(PresentedDialog dialog, DialogClosed result)
    {
        var name = dialog.ViewModelType.Name;
        var outcome = result.Exception != null
            ? "failed"
            : result.IsCancelled ? "cancelled" : "completed";

        if (this.dialogDuration.Enabled)
        {
            this.dialogDuration.Record(
                result.Duration.TotalSeconds,
                new KeyValuePair<string, object?>(NavigationTelemetry.DialogTag, name),
                new KeyValuePair<string, object?>(NavigationTelemetry.DialogOutcomeTag, outcome)
            );
        }

        if (!this.source.HasListeners())
            return;

        var activity = this.StartBackdated("dialog " + name, dialog.ShownAt);
        if (activity == null)
            return;

        activity.SetTag(NavigationTelemetry.DialogTag, name);
        activity.SetTag(NavigationTelemetry.DialogOutcomeTag, outcome);

        if (result.Exception != null)
        {
            activity.SetStatus(ActivityStatusCode.Error, result.Exception.Message);
            activity.AddException(result.Exception);
        }

        Finish(activity, dialog.ShownAt, result.Duration);
    }


    /// <summary>
    /// Starts a root span at <paramref name="startedAt"/>, leaving <see cref="Activity.Current"/>
    /// as it found it.
    /// </summary>
    Activity? StartBackdated(string name, DateTimeOffset startedAt)
    {
        var previous = Activity.Current;
        try
        {
            // The callback runs in whatever context finished the navigation - parenting the span
            // on that would be a coincidence, not a relationship.
            Activity.Current = null;
            return this.source.StartActivity(name, ActivityKind.Internal, default(ActivityContext), startTime: startedAt);
        }
        finally
        {
            Activity.Current = previous;
        }
    }


    static void Finish(Activity activity, DateTimeOffset startedAt, TimeSpan duration)
    {
        var previous = Activity.Current;
        activity.SetEndTime(startedAt.UtcDateTime + duration);
        activity.Stop();

        // Stop() makes the span's parent (none) current again - put back what was there.
        Activity.Current = previous;
    }


    /// <summary>
    /// The route the navigation settled on - never parameter values, so the metric stays low
    /// cardinality. Back navigation has no route of its own.
    /// </summary>
    public static string GetRoute(NavigationFinished navigation)
    {
        if (navigation.Navigation.NavigationType == NavigationType.SwitchShell)
            return navigation.Uri;

        return NavigationUri.GetTargetRoute(navigation.Uri)
            ?? NavigationUri.GetTargetRoute(navigation.Navigation.Uri)
            ?? navigation.Navigation.NavigationType switch
            {
                NavigationType.PopToRoot => "(root)",
                _ => "(back)"
            };
    }


    static string StripQuery(string uri)
    {
        var index = uri.IndexOfAny(['?', '#']);
        return index < 0 ? uri : uri.Substring(0, index);
    }


    static string ToTag(NavigationOutcome outcome) => outcome switch
    {
        NavigationOutcome.Completed => "completed",
        NavigationOutcome.Cancelled => "cancelled",
        NavigationOutcome.Redirected => "redirected",
        _ => "failed"
    };

    static string ToTag(NavigationSource source) => source switch
    {
        NavigationSource.Navigator => "navigator",
        NavigationSource.Shell => "shell",
        NavigationSource.AppLink => "applink",
        NavigationSource.Shortcut => "shortcut",
        NavigationSource.Notification => "notification",
        _ => source.ToString().ToLowerInvariant()
    };

    static string ToTag(NavigationType type) => type switch
    {
        NavigationType.Push => "push",
        NavigationType.SetRoot => "setroot",
        NavigationType.GoBack => "goback",
        NavigationType.PopToRoot => "poptoroot",
        NavigationType.SwitchShell => "switchshell",
        _ => type.ToString().ToLowerInvariant()
    };
}
