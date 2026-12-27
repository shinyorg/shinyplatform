using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Shiny;


/// <summary>
/// Names for the traces and metrics Shiny MAUI Shell records once
/// <see cref="ShinyAppBuilder.AddNavigationTelemetry"/> is called. Hand them to your telemetry
/// pipeline, eg. OpenTelemetry:
/// <code>
/// builder.Services.AddOpenTelemetry()
///     .WithTracing(x => x.AddSource(NavigationTelemetry.ActivitySourceName))
///     .WithMetrics(x => x.AddMeter(NavigationTelemetry.MeterName));
/// </code>
/// </summary>
/// <remarks>
/// Built on <see cref="System.Diagnostics"/> only - no OpenTelemetry package is needed by the
/// library, and nothing is recorded until a listener subscribes to the source or meter.
/// </remarks>
public static class NavigationTelemetry
{
    /// <summary>The <see cref="ActivitySource"/> name: one span per navigation and per <c>ShowDialog</c>.</summary>
    public const string ActivitySourceName = "Shiny.Maui.Shell";

    /// <summary>The <see cref="Meter"/> name.</summary>
    public const string MeterName = "Shiny.Maui.Shell";

    /// <summary>Histogram, in seconds, of every navigation - tagged with route, source, type and outcome.</summary>
    public const string NavigationDuration = "shiny.navigation.duration";

    /// <summary>Histogram, in seconds, of how long each <c>ShowDialog</c> dialog stayed open - tagged with the ViewModel and outcome.</summary>
    public const string DialogDuration = "shiny.dialog.duration";

    /// <summary>Tag: the route the navigation lands on (low cardinality - no query string, no parameter values).</summary>
    public const string RouteTag = "shiny.navigation.route";

    /// <summary>Tag: <see cref="Shiny.NavigationSource"/>.</summary>
    public const string SourceTag = "shiny.navigation.source";

    /// <summary>Tag: <see cref="Shiny.NavigationType"/>.</summary>
    public const string TypeTag = "shiny.navigation.type";

    /// <summary>Tag: <see cref="NavigationOutcome"/>, lower case.</summary>
    public const string OutcomeTag = "shiny.navigation.outcome";

    /// <summary>Span tag: where the navigation started, without a query string.</summary>
    public const string FromTag = "shiny.navigation.from";

    /// <summary>Span tag: where the navigation settled, without a query string.</summary>
    public const string UriTag = "shiny.navigation.uri";

    /// <summary>Span tag: <see cref="NavigationDirection"/>.</summary>
    public const string DirectionTag = "shiny.navigation.direction";

    /// <summary>Span tag: what Shell said it was doing, for Shell-driven navigation (tab, flyout, back).</summary>
    public const string ShellSourceTag = "shiny.navigation.shell_source";

    /// <summary>Span tag: how many times interceptors redirected the navigation.</summary>
    public const string RedirectsTag = "shiny.navigation.redirects";

    /// <summary>Span tag: the type of the interceptor or ViewModel that cancelled.</summary>
    public const string CancelledByTag = "shiny.navigation.cancelled_by";

    /// <summary>Tag: the dialog ViewModel type name.</summary>
    public const string DialogTag = "shiny.dialog.viewmodel";

    /// <summary>Tag: <c>completed</c>, <c>cancelled</c> or <c>failed</c>.</summary>
    public const string DialogOutcomeTag = "shiny.dialog.outcome";


    internal static readonly ActivitySource Source = new(ActivitySourceName);
    internal static readonly Meter Meter = new(MeterName);
}
