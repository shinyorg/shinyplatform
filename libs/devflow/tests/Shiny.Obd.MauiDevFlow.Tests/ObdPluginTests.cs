using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shiny.Obd;
using Shiny.Obd.Commands;
using Shiny.Obd.Emulator;
using Shiny.Obd.MauiDevFlow;

namespace Shiny.MauiDevFlow.Tests;

public class ObdPluginTests
{
    const string Ns = ObdDevFlowExtension.ExtensionNamespace;

    [Fact]
    public async Task Emulator_AnswersTheAppsConnection_AndEveryCommandIsRecorded()
    {
        await using var host = StartWithEmulator();
        var connection = host.Services.GetRequiredService<IObdConnection>();

        await connection.Connect();
        // The default car (a Honda Civic) idles at 700 rpm.
        var idle = host.Services.GetRequiredService<ObdEmulatorState>().Find(0x01, 0x0C)!.Number;
        Assert.Equal(idle, await connection.Execute(StandardCommands.EngineRpm));

        var status = await host.CallAsync(Ns, "status");
        Assert.True(status.GetProperty("emulator").GetBoolean());
        Assert.True(status.GetProperty("recording").GetBoolean());
        Assert.True(status.GetProperty("connected").GetBoolean());
        Assert.Contains("ELM327 v1.5", status.Str("adapter"));
        Assert.Equal("Elm327", status.Str("adapterType"));
        Assert.Equal("EmulatorObdTransport", status.Str("transport"));

        await host.WaitForEventAsync(Ns, "exchanges", e => e.Str("kind") == "connect" && e.Str("outcome") == "ok");
        var ati = await host.WaitForEventAsync(Ns, "exchanges", e => e.Str("command") == "ATI");
        Assert.Contains("ELM327", ati.Str("response"));
        var request = await host.WaitForEventAsync(Ns, "exchanges", e => e.Str("command") == "010C");
        Assert.Equal("ok", request.Str("outcome"));
        Assert.Equal("app", request.Str("source"));
        Assert.Contains("41 0C", request.Str("response"));
    }

    [Fact]
    public async Task SetValue_ChangesWhatTheAppReads_ByPidOrName()
    {
        await using var host = StartWithEmulator();
        var connection = host.Services.GetRequiredService<IObdConnection>();
        await connection.Connect();

        var set = await host.CallAsync(Ns, "set_value", new { parameter = "0C", value = 3000 });
        Assert.Equal("Engine RPM", set.Str("name"));
        Assert.Equal("3000", set.Str("value"));
        Assert.Equal(3000, await connection.Execute(StandardCommands.EngineRpm));

        await host.CallAsync(Ns, "set_value", new { parameter = "vehicle speed", value = "88" });
        Assert.Equal(88, await connection.Execute(StandardCommands.VehicleSpeed));
    }

    [Fact]
    public async Task SetValue_RejectsUnknownParametersAndOutOfRangeValues()
    {
        await using var host = StartWithEmulator();

        var unknown = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "set_value", new { parameter = "warp drive", value = 1 }));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);

        var tooFast = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "set_value", new { parameter = "010D", value = 900 }));
        Assert.Equal(HttpStatusCode.BadRequest, tooFast.StatusCode);
    }

    [Fact]
    public async Task SetDtcs_ChangesTheFaultCodesTheAppReads()
    {
        await using var host = StartWithEmulator();
        var connection = host.Services.GetRequiredService<IObdConnection>();
        await connection.Connect();

        var result = await host.CallAsync(Ns, "set_dtcs", new { stored = new[] { "P0171", "p0300" }, pending = Array.Empty<string>() });
        Assert.Equal(["P0171", "P0300"], result.GetProperty("stored").EnumerateArray().Select(e => e.GetString()));
        Assert.True(result.GetProperty("milOn").GetBoolean());

        var stored = await connection.Execute(DtcReadCommand.Stored);
        Assert.Equal(["P0171", "P0300"], stored);
        Assert.Empty(await connection.Execute(DtcReadCommand.Pending));

        var invalid = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "set_dtcs", new { stored = new[] { "X1234" } }));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task EngineOff_MakesTheCarStopAnswering_AndTheFeedSaysSo()
    {
        await using var host = StartWithEmulator();
        var connection = host.Services.GetRequiredService<IObdConnection>();
        await connection.Connect();

        await host.CallAsync(Ns, "set_dtcs", new { engineOff = true });

        await Assert.ThrowsAsync<ObdException>(() => connection.Execute(StandardCommands.EngineRpm));
        var evt = await host.WaitForEventAsync(Ns, "exchanges", e => e.Str("command") == "010C");
        Assert.Equal("UNABLE TO CONNECT", evt.Str("response"));
        Assert.Equal("bus_error", evt.Str("outcome"));

        var exchanges = await host.CallAsync(Ns, "exchanges", new { outcome = "bus_error" });
        Assert.Equal("010C", Assert.Single(exchanges.EnumerateArray()).Str("command"));
    }

    [Fact]
    public async Task Emulator_ListsTheCar_AndScenariosDriveIt()
    {
        await using var host = StartWithEmulator();

        var emulator = await host.CallAsync(Ns, "emulator", new { contains = "rpm" });
        Assert.Equal("010C", Assert.Single(emulator.GetProperty("parameters").EnumerateArray()).Str("pid"));
        Assert.Contains("City driving", emulator.GetProperty("scenarios").EnumerateArray().Select(s => s.GetString()));
        Assert.False(emulator.GetProperty("scenario").GetProperty("running").GetBoolean());

        var started = await host.CallAsync(Ns, "start_scenario", new { name = "highway" });
        Assert.True(started.GetProperty("running").GetBoolean());
        Assert.Equal("Busy highway", started.Str("name"));

        var player = host.Services.GetRequiredService<DrivingScenarioPlayer>();
        var deadline = DateTime.UtcNow.AddSeconds(5);
        // The drive ticks five times a second; the first tick writes the engine read-outs.
        while (player.Rpm <= 0 && DateTime.UtcNow < deadline)
            await Task.Delay(50);
        Assert.True(player.Rpm > 0);

        await host.CallAsync(Ns, "stop_scenario");
        Assert.False(player.IsRunning);
    }

    [Fact]
    public async Task SendRaw_GoesThroughTheAppsConnection_AndIsMarkedAsFromDevFlow()
    {
        await using var host = StartWithEmulator();

        var notConnected = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "send_raw", new { command = "ATRV" }));
        Assert.Equal(HttpStatusCode.Conflict, notConnected.StatusCode);

        await host.Services.GetRequiredService<IObdConnection>().Connect();
        var result = await host.CallAsync(Ns, "send_raw", new { command = "ATRV" });
        Assert.EndsWith("V", result.Str("response"));

        var evt = await host.WaitForEventAsync(Ns, "exchanges", e => e.Str("command") == "ATRV");
        Assert.Equal("devflow", evt.Str("source"));
        var mine = await host.CallAsync(Ns, "exchanges", new { source = "devflow" });
        Assert.Single(mine.EnumerateArray());

        var descriptor = await host.GetExtensionAsync(Ns);
        Assert.True(descriptor.Tools.Single(t => t.Name == "send_raw").Annotations!.Destructive);
    }

    [Fact]
    public async Task RealTransport_IsWrapped_AndFailuresAreRecordedAndRethrown()
    {
        var transport = new FakeTransport();
        var services = new ServiceCollection();
        // What AddShinyObdWifi and the other transports register.
        services.TryAddSingleton<IObdTransport>(transport);
        services.TryAddSingleton<IObdConnection>(sp => new ObdConnection(sp.GetRequiredService<IObdTransport>()));
        services.AddShinyObdDevFlow();
        await using var host = PluginHost.Start(services.BuildServiceProvider());

        var connection = host.Services.GetRequiredService<IObdConnection>();
        await connection.Connect();
        Assert.Equal("41 0D 2A", await connection.SendRaw("010D"));
        transport.Fail = new TimeoutException("adapter went quiet");
        await Assert.ThrowsAsync<TimeoutException>(() => connection.SendRaw("010C"));

        var ok = await host.WaitForEventAsync(Ns, "exchanges", e => e.Str("command") == "010D");
        Assert.Equal("41 0D 2A", ok.Str("response"));
        var failed = await host.WaitForEventAsync(Ns, "exchanges", e => e.Str("command") == "010C");
        Assert.Equal("error", failed.Str("outcome"));
        Assert.Equal("TimeoutException: adapter went quiet", failed.Str("error"));

        var status = await host.CallAsync(Ns, "status");
        Assert.False(status.GetProperty("emulator").GetBoolean());
        Assert.True(status.GetProperty("recording").GetBoolean());
        Assert.Equal(nameof(FakeTransport), status.Str("transport"));
        Assert.Equal(1, status.GetProperty("errors").GetInt32());
        Assert.False(status.GetProperty("emulatorAvailable").GetBoolean());

        var noEmulator = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "set_value", new { parameter = "0C", value = 1 }));
        Assert.Equal(HttpStatusCode.Conflict, noEmulator.StatusCode);
    }

    [Fact]
    public async Task PluginRegisteredBeforeTheTransport_SaysItIsNotRecording()
    {
        var services = new ServiceCollection();
        services.AddShinyObdDevFlow();
        services.TryAddSingleton<IObdTransport>(new FakeTransport());
        await using var host = PluginHost.Start(services.BuildServiceProvider());

        var status = await host.CallAsync(Ns, "status");
        Assert.False(status.GetProperty("recording").GetBoolean());
        Assert.Contains("after the transport registration", status.Str("warning"));
    }

    [Fact]
    public async Task UseEmulator_ReplacesATransportRegisteredBeforeOrAfter()
    {
        var before = new ServiceCollection();
        before.TryAddSingleton<IObdTransport>(new FakeTransport());
        before.AddShinyObdDevFlow(o => o.UseEmulator = true);

        var after = new ServiceCollection();
        after.AddShinyObdDevFlow(o => o.UseEmulator = true);
        after.TryAddSingleton<IObdTransport>(new FakeTransport());

        foreach (var services in new[] { before, after })
        {
            await using var provider = services.BuildServiceProvider();
            var transport = provider.GetRequiredService<IObdTransport>();
            await transport.Connect();
            Assert.Contains("ELM327", await transport.Send("ATI\r"));
        }
    }

    [Fact]
    public async Task Clear_EmptiesTheFeedAndCounters()
    {
        await using var host = StartWithEmulator();
        await host.Services.GetRequiredService<IObdConnection>().Connect();

        await host.CallAsync(Ns, "clear");

        Assert.Empty(await host.ReadStreamAsync(Ns, "exchanges"));
        Assert.Equal(0, (await host.CallAsync(Ns, "status")).GetProperty("commands").GetInt32());
    }

    [Fact]
    public void RegisteringTwice_AddsThePluginOnce()
    {
        var services = new ServiceCollection().AddShinyObdDevFlow(o => o.UseEmulator = true).AddShinyObdDevFlow(o => o.UseEmulator = true);
        Assert.Single(services, d => d.ServiceType == typeof(ObdDevFlowRecorder));
        Assert.Single(services, d => d.ServiceType == typeof(IObdTransport));
    }

    static PluginHost StartWithEmulator()
    {
        var services = new ServiceCollection();
        // What the app adds in a debug build: a virtual car instead of the adapter.
        services.AddShinyObdDevFlow(o => o.UseEmulator = true);
        return PluginHost.Start(services.BuildServiceProvider());
    }

    sealed class FakeTransport : IObdTransport
    {
        public Exception? Fail { get; set; }
        public bool IsConnected { get; private set; }

        public Task Connect(CancellationToken ct = default)
        {
            IsConnected = true;
            return Task.CompletedTask;
        }

        public Task Disconnect()
        {
            IsConnected = false;
            return Task.CompletedTask;
        }

        public Task<string> Send(string command, CancellationToken ct = default)
        {
            if (Fail is { } fail)
                throw fail;
            return Task.FromResult(command.Trim() switch
            {
                "ATI" => "ELM327 v2.1",
                "010D" => "41 0D 2A",
                _ => "OK"
            });
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
