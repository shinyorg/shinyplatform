using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Shiny.Health;
using Shiny.Health.MauiDevFlow;

namespace Shiny.MauiDevFlow.Tests;

public class HealthPluginTests
{
    const string Ns = HealthDevFlowExtension.ExtensionNamespace;

    static readonly DateTimeOffset Now = DateTimeOffset.Now;

    [Fact]
    public async Task AppReads_AreRecorded_WithCountTotalAndAverage()
    {
        var fake = new FakeHealthService();
        fake.Add(new NumericHealthResult(DataType.StepCount, Now.AddHours(-2), Now.AddHours(-1), 1000));
        fake.Add(new NumericHealthResult(DataType.StepCount, Now.AddHours(-1), Now, 3000));
        await using var host = Start(fake);
        var health = host.Services.GetRequiredService<IHealthService>();

        var steps = await health.GetStepCounts(Now.AddDays(-1), Now.AddMinutes(1), Interval.Hours);
        Assert.Equal(2, steps.Count);

        var evt = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "read");
        Assert.Equal("stepCount", evt.Str("dataType"));
        Assert.Equal("app", evt.Str("source"));
        Assert.Equal("hours", evt.Str("interval"));
        Assert.Equal(2, evt.GetProperty("count").GetInt32());
        Assert.Equal(4000, evt.GetProperty("total").GetDouble());
        Assert.Equal(2000, evt.GetProperty("average").GetDouble());
        Assert.Equal("ok", evt.Str("outcome"));
    }

    [Fact]
    public async Task AppWrites_AreRecordedWithTheSample_AndFailuresStillThrow()
    {
        var fake = new FakeHealthService();
        await using var host = Start(fake);
        var health = host.Services.GetRequiredService<IHealthService>();

        await health.Write(new BloodPressureResult(Now, Now, 120, 80));
        fake.Fail = new UnauthorizedAccessException("not authorized");
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => health.Write(new NumericHealthResult(DataType.Weight, Now, Now, 70)));

        var ok = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "write" && e.Str("dataType") == "bloodPressure");
        Assert.Contains("\"systolic\":120", ok.Str("detail"));
        var failed = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "write" && e.Str("dataType") == "weight");
        Assert.Equal("error", failed.Str("outcome"));
        Assert.Equal("UnauthorizedAccessException: not authorized", failed.Str("error"));

        var status = await host.CallAsync(Ns, "status");
        Assert.Equal(2, status.GetProperty("writes").GetInt32());
        Assert.Equal(1, status.GetProperty("errors").GetInt32());
    }

    [Fact]
    public async Task CaptureValuesOff_LeavesTheSampleOut()
    {
        await using var host = Start(new FakeHealthService(), o => o.CaptureValues = false);
        await host.Services.GetRequiredService<IHealthService>().Write(new NumericHealthResult(DataType.HeartRate, Now, Now, 61));

        var evt = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "write");
        Assert.Null(evt.Str("detail"));
    }

    [Fact]
    public async Task Read_ReturnsNumericAndRecordData_ForATimeRange()
    {
        var fake = new FakeHealthService();
        fake.Add(new NumericHealthResult(DataType.HeartRate, Now.AddMinutes(-30), Now.AddMinutes(-29), 64));
        fake.Add(new NumericHealthResult(DataType.HeartRate, Now.AddHours(-5), Now.AddHours(-5), 99));
        fake.Add(new WorkoutResult(Now.AddHours(-3), Now.AddHours(-2), WorkoutType.Running, 450, 5000, "Morning run"));
        await using var host = Start(fake);

        var heart = await host.CallAsync(Ns, "read", new { dataType = "heart_rate", hours = 2, to = Now.AddMinutes(1).ToString("O") });
        Assert.Equal("heartRate", heart.Str("dataType"));
        Assert.Equal("hours", heart.Str("interval"));
        Assert.Equal(64, Assert.Single(heart.GetProperty("results").EnumerateArray()).GetProperty("value").GetDouble());

        var workouts = await host.CallAsync(Ns, "read", new { dataType = "Workout" });
        Assert.Null(workouts.Str("interval"));
        var run = Assert.Single(workouts.GetProperty("results").EnumerateArray());
        Assert.Equal("running", run.Str("workout"));
        Assert.Equal("Morning run", run.Str("title"));

        var evt = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "read" && e.Str("dataType") == "workout");
        Assert.Equal("devflow", evt.Str("source"));
    }

    [Fact]
    public async Task Read_RejectsUnknownTypesAndBadRanges()
    {
        await using var host = Start(new FakeHealthService());

        var unknown = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "read", new { dataType = "mood" }));
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);

        var backwards = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "read", new { dataType = "steps", from = Now.ToString("O"), to = Now.AddHours(-1).ToString("O") }));
        Assert.Equal(HttpStatusCode.BadRequest, backwards.StatusCode);
    }

    [Fact]
    public async Task WriteSample_WritesNumericAndStructuredSamples()
    {
        var fake = new FakeHealthService();
        await using var host = Start(fake);

        await host.CallAsync(Ns, "write_sample", new { dataType = "StepCount", value = 1234 });
        await host.CallAsync(Ns, "write_sample", new { dataType = "BloodPressure", systolic = 118, diastolic = 76 });
        await host.CallAsync(Ns, "write_sample", new { dataType = "Workout", workout = "cycling", energyKilocalories = 300, start = Now.AddHours(-1).ToString("O"), end = Now.ToString("O") });
        await host.CallAsync(Ns, "write_sample", new { dataType = "Nutrition", name = "Apple", meal = "snack", energyKilocalories = 95, carbohydratesGrams = 25 });

        var steps = Assert.IsType<NumericHealthResult>(fake.Samples[0]);
        Assert.Equal((DataType.StepCount, 1234d), (steps.Type, steps.Value));
        Assert.Equal(TimeSpan.FromMinutes(1), steps.End - steps.Start);
        var pressure = Assert.IsType<BloodPressureResult>(fake.Samples[1]);
        Assert.Equal((118d, 76d), (pressure.Systolic, pressure.Diastolic));
        var ride = Assert.IsType<WorkoutResult>(fake.Samples[2]);
        Assert.Equal((WorkoutType.Cycling, 300d), (ride.Workout, ride.TotalEnergyKilocalories));
        Assert.Equal(TimeSpan.FromHours(1), ride.End - ride.Start);
        var apple = Assert.IsType<NutritionResult>(fake.Samples[3]);
        Assert.Equal((MealType.Snack, "Apple", 25d), (apple.Meal, apple.Name, apple.CarbohydratesGrams));

        var evt = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "write" && e.Str("dataType") == "stepCount");
        Assert.Equal("devflow", evt.Str("source"));

        var descriptor = await host.GetExtensionAsync(Ns);
        Assert.True(descriptor.Tools.Single(t => t.Name == "write_sample").Annotations!.Destructive);
    }

    [Fact]
    public async Task WriteSample_ReportsMissingValuesAndPlatformFailures()
    {
        var fake = new FakeHealthService();
        await using var host = Start(fake);

        var missing = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "write_sample", new { dataType = "Weight" }));
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        var badEnum = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "write_sample", new { dataType = "Workout", workout = "jousting" }));
        Assert.Equal(HttpStatusCode.BadRequest, badEnum.StatusCode);
        Assert.Empty(fake.Samples);

        fake.Fail = new InvalidOperationException("Failed to save health data");
        var failed = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "write_sample", new { dataType = "Weight", value = 70 }));
        Assert.Equal(HttpStatusCode.BadGateway, failed.StatusCode);
        var evt = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "write");
        Assert.Equal("error", evt.Str("outcome"));
    }

    [Fact]
    public async Task RequestPermissions_AsksForTheTypes_AndRecordsWhatWasGranted()
    {
        var fake = new FakeHealthService();
        fake.Denied.Add(DataType.HeartRate);
        await using var host = Start(fake);

        var result = await host.CallAsync(Ns, "request_permissions", new { dataTypes = new[] { "steps", "HeartRate" }, access = "write" });
        var granted = result.EnumerateArray().ToDictionary(r => r.Str("dataType")!, r => r.GetProperty("granted").GetBoolean());
        Assert.Equal(new Dictionary<string, bool> { ["stepCount"] = true, ["heartRate"] = false }, granted);
        Assert.Equal([(PermissionType.Write, DataType.StepCount), (PermissionType.Write, DataType.HeartRate)], fake.PermissionRequests);

        var evt = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "permissions");
        Assert.Contains("HeartRate:denied", evt.Str("detail"));
    }

    [Fact]
    public async Task Observe_FeedsNewSamplesIntoTheStream_UntilStopped()
    {
        var fake = new FakeHealthService();
        await using var host = Start(fake);

        await host.CallAsync(Ns, "observe_start", new { dataType = "HeartRate" });
        await WaitUntil(() => fake.ObserverCount == 1);
        var again = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "observe_start", new { dataType = "HeartRate" }));
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);

        fake.Add(new NumericHealthResult(DataType.HeartRate, Now, Now, 77));
        var observed = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "observed");
        Assert.Equal(77, observed.GetProperty("total").GetDouble());
        Assert.Equal("devflow", observed.Str("source"));

        var status = await host.CallAsync(Ns, "status");
        var observation = Assert.Single(status.GetProperty("observations").EnumerateArray());
        Assert.Equal(1, observation.GetProperty("received").GetInt32());

        var stopped = await host.CallAsync(Ns, "observe_stop", new { dataType = "HeartRate" });
        Assert.Equal("heartRate", Assert.Single(stopped.GetProperty("stopped").EnumerateArray()).GetString());
        await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "observe_stopped");
        await WaitUntil(() => fake.ObserverCount == 0);
        Assert.Empty((await host.CallAsync(Ns, "status")).GetProperty("observations").EnumerateArray());
    }

    [Fact]
    public async Task AppObservations_AreRecordedAsTheApps()
    {
        var fake = new FakeHealthService();
        await using var host = Start(fake);
        using var cts = new CancellationTokenSource();
        var health = host.Services.GetRequiredService<IHealthService>();

        var first = new TaskCompletionSource<HealthResult>();
        var watching = Task.Run(async () =>
        {
            await foreach (var sample in health.Observe(DataType.StepCount, null, cts.Token))
                first.TrySetResult(sample);
        });
        await WaitUntil(() => fake.ObserverCount == 1);
        fake.Add(new NumericHealthResult(DataType.StepCount, Now, Now, 12));

        Assert.Equal(12, ((NumericHealthResult)await first.Task.WaitAsync(TimeSpan.FromSeconds(5))).Value);
        var evt = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "observed");
        Assert.Equal("app", evt.Str("source"));
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => watching);
    }

    [Fact]
    public async Task Status_ReportsTheService_AndAWarningWhenRegisteredAfterThePlugin()
    {
        await using (var host = Start(new FakeHealthService()))
        {
            var status = await host.CallAsync(Ns, "status");
            Assert.True(status.GetProperty("registered").GetBoolean());
            Assert.True(status.GetProperty("available").GetBoolean());
            Assert.True(status.GetProperty("recordingAppCalls").GetBoolean());
            Assert.Equal(nameof(FakeHealthService), status.Str("implementation"));
            Assert.Null(status.Str("warning"));
        }

        var services = new ServiceCollection();
        services.AddShinyHealthDevFlow();
        var fake = new FakeHealthService();
        services.AddSingleton<IHealthService>(fake);
        await using (var host = PluginHost.Start(services.BuildServiceProvider()))
        {
            var status = await host.CallAsync(Ns, "status");
            Assert.False(status.GetProperty("recordingAppCalls").GetBoolean());
            Assert.Contains("after AddHealthIntegration", status.Str("warning"));

            // The tools still work, and record their own calls.
            await host.CallAsync(Ns, "write_sample", new { dataType = "Height", value = 1.8 });
            Assert.Single(fake.Samples);
            await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "write" && e.Str("source") == "devflow");
        }
    }

    [Fact]
    public async Task WithoutAHealthService_StatusSaysSo_AndToolsRefuse()
    {
        var services = new ServiceCollection();
        services.AddShinyHealthDevFlow();
        await using var host = PluginHost.Start(services.BuildServiceProvider());

        var status = await host.CallAsync(Ns, "status");
        Assert.False(status.GetProperty("registered").GetBoolean());
        Assert.Contains("AddHealthIntegration", status.Str("warning"));

        var read = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "read", new { dataType = "steps" }));
        Assert.Equal(HttpStatusCode.Conflict, read.StatusCode);
    }

    [Fact]
    public async Task Clear_EmptiesTheFeedAndCounters()
    {
        await using var host = Start(new FakeHealthService());
        await host.CallAsync(Ns, "read", new { dataType = "steps" });

        await host.CallAsync(Ns, "clear");

        Assert.Empty(await host.ReadStreamAsync(Ns, "events"));
        Assert.Equal(0, (await host.CallAsync(Ns, "status")).GetProperty("reads").GetInt32());
    }

    [Fact]
    public void RegisteringTwice_WrapsOnce()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IHealthService>(new FakeHealthService());
        services.AddShinyHealthDevFlow().AddShinyHealthDevFlow();

        Assert.Single(services, d => d.ServiceType == typeof(HealthDevFlowRecorder));
        using var provider = services.BuildServiceProvider();
        var health = provider.GetRequiredService<IHealthService>();
        Assert.Equal("DevFlowHealthService", health.GetType().Name);
    }

    static PluginHost Start(FakeHealthService fake, Action<HealthDevFlowOptions>? configure = null)
    {
        var services = new ServiceCollection();
        // Stands in for AddHealthIntegration, which registers HealthKit or Health Connect on iOS and Android.
        services.AddSingleton<IHealthService>(fake);

        // What the app adds in a debug build, after the health registration.
        services.AddShinyHealthDevFlow(configure);
        return PluginHost.Start(services.BuildServiceProvider());
    }

    static async Task WaitUntil(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
                throw new Xunit.Sdk.XunitException("Timed out.");
            await Task.Delay(20);
        }
    }
}
