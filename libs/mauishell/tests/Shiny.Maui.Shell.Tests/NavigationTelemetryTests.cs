using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Shiny.Infrastructure;
using Shouldly;

namespace Shiny.Maui.Shell.Tests;


/// <summary>
/// <see cref="NavigationTelemetryObserver"/> - what reaches a listener on the public source and
/// meter names. Runs serially because both are process-wide.
/// </summary>
[Collection(nameof(NavigationTelemetryTests))]
public class NavigationTelemetryTests : IDisposable
{
    readonly List<Activity> activities = new();
    readonly List<(string Name, double Value, Dictionary<string, object?> Tags)> measurements = new();
    readonly ActivityListener activityListener;
    readonly MeterListener meterListener;


    public NavigationTelemetryTests()
    {
        this.activityListener = new ActivityListener
        {
            ShouldListenTo = x => x.Name == NavigationTelemetry.ActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = x => { lock (this.activities) this.activities.Add(x); }
        };
        ActivitySource.AddActivityListener(this.activityListener);

        this.meterListener = new MeterListener
        {
            InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == NavigationTelemetry.MeterName)
                    listener.EnableMeasurementEvents(instrument);
            }
        };
        this.meterListener.SetMeasurementEventCallback<double>((instrument, value, tags, _) =>
        {
            var dict = new Dictionary<string, object?>();
            foreach (var tag in tags)
                dict[tag.Key] = tag.Value;

            lock (this.measurements)
                this.measurements.Add((instrument.Name, value, dict));
        });
        this.meterListener.Start();
    }


    public void Dispose()
    {
        this.activityListener.Dispose();
        this.meterListener.Dispose();
    }


    static NavigationStarted Started(
        string uri,
        NavigationType type = NavigationType.Push,
        NavigationSource source = NavigationSource.Navigator,
        string? from = "//main/home"
    ) => new(
        1,
        source,
        type,
        uri,
        from,
        null,
        new Dictionary<string, object>(),
        null,
        DateTimeOffset.Now.AddMilliseconds(-250)
    );


    static NavigationFinished Finished(
        NavigationStarted started,
        NavigationOutcome outcome = NavigationOutcome.Completed,
        string? uri = null,
        object? cancelledBy = null,
        Exception? exception = null
    ) => new(
        started,
        outcome,
        uri ?? started.Uri,
        Array.Empty<NavigationRedirect>(),
        cancelledBy,
        exception,
        TimeSpan.FromMilliseconds(250)
    );


    List<Activity> Spans(string name) => this.activities.Where(x => x.DisplayName == name).ToList();


    [Fact]
    public void Navigation_RecordsSpan_WithLowCardinalityRouteAndTags()
    {
        var observer = new NavigationTelemetryObserver();
        var started = Started("detail?id=42");

        observer.OnNavigationFinished(Finished(started));

        var span = this.Spans("navigate detail").ShouldHaveSingleItem();
        span.GetTagItem(NavigationTelemetry.RouteTag).ShouldBe("detail");
        span.GetTagItem(NavigationTelemetry.UriTag).ShouldBe("detail"); // query values never recorded
        span.GetTagItem(NavigationTelemetry.FromTag).ShouldBe("//main/home");
        span.GetTagItem(NavigationTelemetry.SourceTag).ShouldBe("navigator");
        span.GetTagItem(NavigationTelemetry.TypeTag).ShouldBe("push");
        span.GetTagItem(NavigationTelemetry.OutcomeTag).ShouldBe("completed");
        span.Duration.ShouldBe(TimeSpan.FromMilliseconds(250));
        span.StartTimeUtc.ShouldBe(started.StartedAt.UtcDateTime);
        span.Parent.ShouldBeNull();
    }


    [Fact]
    public void Navigation_RecordsDurationHistogram()
    {
        var observer = new NavigationTelemetryObserver();

        observer.OnNavigationFinished(Finished(Started("//main/orders?page=2", NavigationType.SetRoot, NavigationSource.Shell)));

        var m = this.measurements.Single(x => x.Name == NavigationTelemetry.NavigationDuration && Equals(x.Tags[NavigationTelemetry.RouteTag], "orders"));
        m.Value.ShouldBe(0.25, 0.0001);
        m.Tags[NavigationTelemetry.SourceTag].ShouldBe("shell");
        m.Tags[NavigationTelemetry.TypeTag].ShouldBe("setroot");
        m.Tags[NavigationTelemetry.OutcomeTag].ShouldBe("completed");
    }


    [Fact]
    public void Failure_MarksSpanAsError()
    {
        var observer = new NavigationTelemetryObserver();

        observer.OnNavigationFinished(Finished(
            Started("broken"),
            NavigationOutcome.Failed,
            exception: new InvalidOperationException("no such route")
        ));

        var span = this.Spans("navigate broken").ShouldHaveSingleItem();
        span.Status.ShouldBe(ActivityStatusCode.Error);
        span.StatusDescription.ShouldBe("no such route");
        span.Events.ShouldContain(x => x.Name == "exception");
    }


    [Fact]
    public void Cancellation_RecordsWhoCancelled()
    {
        var observer = new NavigationTelemetryObserver();

        observer.OnNavigationFinished(Finished(Started("guarded"), NavigationOutcome.Cancelled, cancelledBy: new GuardInterceptor()));

        var span = this.Spans("navigate guarded").ShouldHaveSingleItem();
        span.GetTagItem(NavigationTelemetry.OutcomeTag).ShouldBe("cancelled");
        span.GetTagItem(NavigationTelemetry.CancelledByTag).ShouldBe(nameof(GuardInterceptor));
    }


    [Theory]
    [InlineData("..", NavigationType.GoBack, "(back)")]
    [InlineData("../..", NavigationType.GoBack, "(back)")]
    [InlineData("../..", NavigationType.PopToRoot, "(root)")]
    [InlineData("../detail", NavigationType.Push, "detail")]
    [InlineData("//main/home/detail?x=1", NavigationType.SetRoot, "detail")]
    [InlineData("TabbedShell", NavigationType.SwitchShell, "TabbedShell")]
    public void Route_IsTheLandingRoute(string uri, NavigationType type, string expected)
        => NavigationTelemetryObserver.GetRoute(Finished(Started(uri, type))).ShouldBe(expected);


    [Fact]
    public void DoesNotDisturbActivityCurrent()
    {
        using var outer = new ActivitySource("test.outer");
        using var listener = new ActivityListener
        {
            ShouldListenTo = x => x.Name == "test.outer",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded
        };
        ActivitySource.AddActivityListener(listener);

        using var ambient = outer.StartActivity("ambient")!;
        var observer = new NavigationTelemetryObserver();

        observer.OnNavigationFinished(Finished(Started("ambienttest")));

        Activity.Current.ShouldBeSameAs(ambient);
        this.Spans("navigate ambienttest").ShouldHaveSingleItem().Parent.ShouldBeNull();
    }


    [Fact]
    public void Dialog_RecordsSpanAndHistogram()
    {
        var observer = new NavigationTelemetryObserver();
        var dialog = DialogObserverTestsAccess.CreatePresentedDialog(new PickDialogViewModel());

        observer.OnDialogClosed(dialog, new DialogClosed(true, null, null, TimeSpan.FromSeconds(2)));

        var span = this.Spans("dialog " + nameof(PickDialogViewModel)).ShouldHaveSingleItem();
        span.GetTagItem(NavigationTelemetry.DialogOutcomeTag).ShouldBe("cancelled");
        this.measurements.ShouldContain(x =>
            x.Name == NavigationTelemetry.DialogDuration &&
            Equals(x.Tags[NavigationTelemetry.DialogTag], nameof(PickDialogViewModel)) &&
            Math.Abs(x.Value - 2) < 0.0001
        );
    }


    [Fact]
    public void AddNavigationTelemetry_RegistersOneInstanceForBothObservers_Idempotently()
    {
        var builder = MauiApp.CreateBuilder(false);
        var app = new ShinyAppBuilder(builder);
        app.AddNavigationTelemetry();
        app.AddNavigationTelemetry();

        var sp = builder.Services.BuildServiceProvider();
        var nav = sp.GetServices<INavigationObserver>().ShouldHaveSingleItem();
        var dialog = sp.GetServices<IDialogObserver>().ShouldHaveSingleItem();
        nav.ShouldBeOfType<NavigationTelemetryObserver>();
        dialog.ShouldBeSameAs(nav);
    }


    class GuardInterceptor : INavigationInterceptor
    {
        public Task<NavigationInterceptorResult> InterceptNavigationAsync(string uri, object? viewModel, CancellationToken cancellationToken)
            => Task.FromResult(NavigationInterceptorResult.Cancel());
    }

    class PickDialogViewModel { }
}


/// <summary><see cref="PresentedDialog"/> has an internal constructor - build one the way the dialog observers do.</summary>
static class DialogObserverTestsAccess
{
    public static PresentedDialog CreatePresentedDialog(object viewModel)
    {
        var ctor = typeof(PresentedDialog)
            .GetConstructors(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .Single();

        return (PresentedDialog)ctor.Invoke([
            1L,
            viewModel,
            typeof(string),
            new ContentPage(),
            (Func<object?, bool>)(_ => true),
            (Func<bool>)(() => true)
        ]);
    }
}
