using Shiny.Infrastructure;

namespace Shiny.Maui.Shell.MauiDevFlow;

/// <summary>Options for the Shiny.Maui.Shell DevFlow plugin.</summary>
public sealed class ShellDevFlowOptions
{
    /// <summary>How many events the plugin keeps. Older ones are dropped.</summary>
    public int Capacity { get; set; } = 1000;

    /// <summary>
    /// Include navigation parameters and dialog text in events. On by default; values are cut to
    /// <see cref="MaxValueLength"/>.
    /// </summary>
    public bool CaptureParameters { get; set; } = true;

    /// <summary>Parameter values, ViewModel property values and dialog text longer than this are cut.</summary>
    public int MaxValueLength { get; set; } = 512;

    /// <summary>The most ViewModel properties the <c>stack</c> tool shows per page.</summary>
    public int MaxProperties { get; set; } = 40;

    /// <summary>
    /// Register an <see cref="INavigationInterceptor"/> that only records, so the feed shows navigation the
    /// app's own code did not start (tab and flyout taps, the back button, app links) and every redirect.
    /// On by default. See the README for the one side effect: Shiny then runs its interceptor pipeline for
    /// every navigation, which it skips in an app with no interceptors of its own.
    /// </summary>
    public bool ObserveInterceptors { get; set; } = true;

    /// <summary>
    /// Start with dialog simulation on: <see cref="IDialogs"/> calls show nothing and wait for the
    /// <c>answer_dialog</c> tool. Useful for simulator builds driven by an AI agent.
    /// </summary>
    public bool SimulateDialogs { get; set; }

    /// <summary>
    /// The source-generated route descriptions, for the <c>routes</c> tool. The plugin can't see the
    /// generated code in the app assembly, so pass it in when the app opts into
    /// <c>ShinyMauiShell_GenerateAiExtensions</c>: <c>o.RouteInfo = nav =&gt; nav.GetGeneratedRouteInfo()</c>.
    /// </summary>
    public Func<INavigator, IEnumerable<GeneratedRouteInfo>>? RouteInfo { get; set; }
}
