using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Shiny;

namespace Sample;

public class NavigationLogger(
    ILogger<NavigationLogger> logger,
    INavigator navigator
) : IMauiInitializeService
{
    ActivityListener? listener;

    public void Initialize(IServiceProvider services)
    {
        // What an OpenTelemetry exporter would receive from AddNavigationTelemetry() - printed
        // rather than exported so the Sample needs no OpenTelemetry packages.
        this.listener = new ActivityListener
        {
            ShouldListenTo = x => x.Name == NavigationTelemetry.ActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity => logger.LogInformation(
                "Span: {Name} {Duration:0}ms [{Outcome}]",
                activity.DisplayName,
                activity.Duration.TotalMilliseconds,
                activity.GetTagItem(NavigationTelemetry.OutcomeTag) ?? activity.GetTagItem(NavigationTelemetry.DialogOutcomeTag)
            )
        };
        ActivitySource.AddActivityListener(this.listener);

        navigator.Navigating += (_, args) =>
        {
            logger.LogInformation(
                "Navigating: {FromUri} -> {ToUri} [{Type}] Params: {Params}",
                args.FromUri,
                args.ToUri,
                args.NavigationType,
                string.Join(", ", args.Parameters.Select(p => $"{p.Key}={p.Value}"))
            );
        };

        navigator.Navigated += (_, args) =>
        {
            logger.LogInformation(
                "Navigated: {ToUri} [{Type}] VM: {ViewModel}",
                args.ToUri,
                args.NavigationType,
                args.ToViewModel?.GetType().Name
            );
        };
    }
}
