using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shiny.Jobs;
using Shiny.Jobs.MauiDevFlow;
using Shiny.Power;

namespace Shiny.MauiDevFlow.Tests;

// The plain net10.0 Shiny.Jobs ships a real JobManager (the in-process foreground runner), so these
// tests register jobs exactly as an app does, with AddJob, and run them through Shiny's own manager.
public class JobsPluginTests
{
    const string Ns = JobsDevFlowExtension.ExtensionNamespace;

    [Fact]
    public async Task Jobs_ListsEachRegistrationWithItsConditions()
    {
        await using var host = Start();

        var jobs = await host.CallAsync(Ns, "jobs");
        Assert.Equal(3, jobs.GetArrayLength());

        var sync = Single(jobs, nameof(SyncJob));
        Assert.Equal(typeof(SyncJob).FullName, sync.Str("fullName"));
        Assert.True(sync.GetProperty("runOnForeground").GetBoolean());
        Assert.Equal("any", sync.Str("requiredInternetAccess"));
        Assert.False(sync.GetProperty("deviceCharging").GetBoolean());
        Assert.Null(sync.Str("lastPluginRun"));

        var failing = Single(jobs, nameof(FailingJob));
        Assert.True(failing.GetProperty("deviceCharging").GetBoolean());
        Assert.True(failing.GetProperty("batteryNotLow").GetBoolean());
        Assert.Equal("none", failing.Str("requiredInternetAccess"));

        var cleanup = Single(jobs, nameof(CleanupJob));
        Assert.Null(cleanup.Str("lastRunTime"));
        Assert.Equal("00:05:00", cleanup.Str("minimumTime"));
    }

    [Fact]
    public async Task Run_RunsTheJob_AndRecordsTheOutcome()
    {
        await using var host = Start();
        var job = host.Services.GetRequiredService<SyncJob>();

        var run = await host.CallAsync(Ns, "run", new { job = nameof(SyncJob) });

        Assert.Equal(1, job.Runs);
        Assert.Equal("ok", run.Str("outcome"));
        Assert.Equal("run", run.Str("trigger"));
        Assert.True(run.GetProperty("durationMs").GetDouble() >= 0);
        Assert.Null(run.Str("error"));

        var evt = await host.WaitForEventAsync(Ns, "runs", e => e.Str("job") == nameof(SyncJob));
        Assert.Equal("ok", evt.Str("outcome"));

        var listed = Single(await host.CallAsync(Ns, "jobs"), nameof(SyncJob));
        Assert.Equal("ok", listed.GetProperty("lastPluginRun").Str("outcome"));
    }

    [Fact]
    public async Task Run_AcceptsTheFullName()
    {
        await using var host = Start();

        var run = await host.CallAsync(Ns, "run", new { job = typeof(CleanupJob).FullName });

        Assert.Equal(nameof(CleanupJob), run.Str("job"));
        Assert.Equal(1, host.Services.GetRequiredService<CleanupJob>().Runs);
    }

    [Fact]
    public async Task Run_RecordsAFailingJobsError()
    {
        await using var host = Start();

        var run = await host.CallAsync(Ns, "run", new { job = nameof(FailingJob) });

        Assert.Equal("error", run.Str("outcome"));
        Assert.Equal("InvalidOperationException: disk full", run.Str("error"));
        var evt = await host.WaitForEventAsync(Ns, "runs", e => e.Str("job") == nameof(FailingJob));
        Assert.Equal("InvalidOperationException: disk full", evt.Str("error"));

        var status = await host.CallAsync(Ns, "status");
        Assert.Equal(1, status.GetProperty("runsRecorded").GetInt32());
        Assert.Equal(1, status.GetProperty("failures").GetInt32());
    }

    [Fact]
    public async Task Run_UnknownJob_IsNotFound()
    {
        await using var host = Start();

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "run", new { job = "NoSuchJob" }));

        Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
        Assert.Empty(await host.ReadStreamAsync(Ns, "runs"));
    }

    [Fact]
    public async Task RunAll_RunsEveryJob_AndRecordsEachOutcome()
    {
        await using var host = Start();

        var result = await host.CallAsync(Ns, "run_all", new { sequential = true });

        Assert.Equal(3, result.GetProperty("count").GetInt32());
        Assert.Equal(1, result.GetProperty("failed").GetInt32());
        Assert.True(result.GetProperty("sequential").GetBoolean());
        Assert.Equal(1, host.Services.GetRequiredService<SyncJob>().Runs);
        Assert.Equal(1, host.Services.GetRequiredService<CleanupJob>().Runs);

        var events = await host.ReadStreamAsync(Ns, "runs");
        Assert.Equal(3, events.Count);
        Assert.All(events, e => Assert.Equal("run_all", e.Str("trigger")));
        Assert.Equal("error", Assert.Single(events, e => e.Str("job") == nameof(FailingJob)).Str("outcome"));
    }

    [Fact]
    public async Task Status_ReportsTheManager_AndThatScheduledRunsAreNotVisible()
    {
        await using var host = Start();

        var status = await host.CallAsync(Ns, "status");

        Assert.True(status.GetProperty("managerRegistered").GetBoolean());
        Assert.Equal("JobManager", status.Str("manager"));
        Assert.Equal("available", status.Str("access"));
        Assert.False(status.GetProperty("isRunning").GetBoolean());
        Assert.Equal(3, status.GetProperty("jobs").GetInt32());
        Assert.False(status.GetProperty("scheduledRunsVisible").GetBoolean());
        Assert.Contains("not visible", status.Str("note"));
    }

    [Fact]
    public async Task RunsTheAppStarts_AreNotInTheFeed_ButJobLastRunTimeShowsThem()
    {
        await using var host = Start();

        // What the OS scheduler does: the manager runs the job, not the plugin.
        var result = await host.Services.GetRequiredService<IJobManager>().RunJob(typeof(CleanupJob));
        Assert.True(result.Success);

        Assert.Empty(await host.ReadStreamAsync(Ns, "runs"));
        var cleanup = Single(await host.CallAsync(Ns, "jobs"), nameof(CleanupJob));
        Assert.NotNull(cleanup.Str("lastRunTime"));
        Assert.Null(cleanup.Str("lastPluginRun"));
    }

    [Fact]
    public async Task WithoutShinyJobs_StatusSaysSo_AndRunConflicts()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddShinyJobsDevFlow();
        await using var host = PluginHost.Start(services.BuildServiceProvider());

        var status = await host.CallAsync(Ns, "status");
        Assert.False(status.GetProperty("managerRegistered").GetBoolean());
        Assert.Equal(0, (await host.CallAsync(Ns, "jobs")).GetArrayLength());

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "run", new { job = nameof(SyncJob) }));
        Assert.Equal(HttpStatusCode.Conflict, ex.StatusCode);
    }

    [Fact]
    public async Task Clear_EmptiesTheFeedAndHistory()
    {
        await using var host = Start();
        await host.CallAsync(Ns, "run", new { job = nameof(SyncJob) });

        await host.CallAsync(Ns, "clear");

        Assert.Empty(await host.ReadStreamAsync(Ns, "runs"));
        Assert.Equal(0, (await host.CallAsync(Ns, "status")).GetProperty("runsRecorded").GetInt32());
        Assert.Null(Single(await host.CallAsync(Ns, "jobs"), nameof(SyncJob)).Str("lastPluginRun"));
    }

    [Fact]
    public void Registering_Twice_AddsThePluginOnce()
    {
        var services = new ServiceCollection().AddShinyJobsDevFlow().AddShinyJobsDevFlow();
        Assert.Single(services, d => d.ServiceType == typeof(JobsDevFlowRecorder));
        Assert.Single(services, d => d.ServiceType == typeof(DevFlowExtensionRegistration));
    }

    static JsonElement Single(JsonElement jobs, string name)
        => Assert.Single(jobs.EnumerateArray(), j => j.Str("job") == name);

    static PluginHost Start()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        // Shiny's AddBattery registers nothing on plain .NET for macOS and Windows, and the in-process
        // JobManager needs one. A battery registered first wins, as it would on Linux or a device.
        services.AddSingleton<IBattery, PluggedInBattery>();
        services.AddJob<SyncJob>(r => r.WithForeground().WithInternet(InternetAccess.Any));
        services.AddJob<FailingJob>(r => r.WithCharging().WithBatteryNotLow());
        services.AddJob<CleanupJob>();

        // What the app adds in a debug build. The agent finds the plugin in the services.
        services.AddShinyJobsDevFlow();

        return PluginHost.Start(services.BuildServiceProvider());
    }
}

public class SyncJob : IJob
{
    public int Runs { get; private set; }

    public Task Run(CancellationToken cancelToken)
    {
        Runs++;
        return Task.CompletedTask;
    }
}

public class FailingJob : IJob
{
    public Task Run(CancellationToken cancelToken) => throw new InvalidOperationException("disk full");
}

public class CleanupJob : Job
{
    public CleanupJob(ILogger<CleanupJob> logger) : base(logger) => MinimumTime = TimeSpan.FromMinutes(5);

    public int Runs { get; private set; }

    protected override Task RunJob(CancellationToken cancelToken)
    {
        Runs++;
        return Task.CompletedTask;
    }
}

public class PluggedInBattery : IBattery
{
    public BatteryState Status => BatteryState.Charging;
    public double Level => 1;
    public BatteryPowerSource PowerSource => BatteryPowerSource.AC;
    public EnergySaverStatus EnergySaverStatus => EnergySaverStatus.Off;
    public event EventHandler? Changed { add { } remove { } }
}
