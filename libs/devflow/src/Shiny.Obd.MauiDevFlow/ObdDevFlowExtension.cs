using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.MauiDevFlow;
using Shiny.Obd.Emulator;

namespace Shiny.Obd.MauiDevFlow;

/// <summary>
/// DevFlow plugin for Shiny.Obd. Registered by
/// <see cref="ObdDevFlowServiceCollectionExtensions.AddShinyObdDevFlow"/>.
/// </summary>
public sealed class ObdDevFlowExtension(ObdDevFlowRecorder recorder, IServiceProvider services)
    : DevFlowExtension(
        ExtensionNamespace,
        "Shiny.Obd: every command the app sends to the OBD-II adapter and the reply with timing, raw commands, and an in-process ELM327 emulator whose values, fault codes and driving scenarios an agent can set.")
{
    /// <summary>The DevFlow namespace the plugin is served under.</summary>
    public const string ExtensionNamespace = "org.shiny.obd";

    const string Category = "obd";
    static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(10);

    /// <summary>Tools are published to MCP as <c>ext_obd_*</c>.</summary>
    public override string? ToolPrefix => "obd";

    /// <inheritdoc />
    protected override void Configure(IDevFlowExtensionBuilder builder)
    {
        builder.MapTool(
            "status",
            "Whether the app is connected to an OBD adapter, which transport it uses (or the in-process emulator), the adapter it detected and the protocol negotiated, and how many commands were sent and failed. Call this first.",
            "GET",
            "/status",
            Tool.Sync(_ => GetStatus()),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "exchanges",
            "Recent commands sent to the adapter with the reply, duration and outcome, newest first. Outcome no_data, unknown_command or bus_error means the adapter answered but not with data. Use it to see what the app asks the car and what came back.",
            "GET",
            "/exchanges",
            Tool.Sync(GetExchanges),
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "contains": { "type": "string", "description": "Only commands containing this text, e.g. 010C or AT." },
                    "outcome": { "type": "string", "description": "Only this outcome: ok, no_data, unknown_command, bus_error, empty, error or cancelled." },
                    "source": { "type": "string", "enum": ["app", "devflow"], "description": "Only commands the app sent, or only the plugin's own." },
                    "limit": { "type": "integer", "description": "How many to return. Default 50." }
                  }
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "send_raw",
            "Sends one raw command to the adapter the app is connected to and returns the reply: an AT command (ATI, ATRV, ATDPN) or an OBD request in hex (010C is engine RPM, 03 reads stored fault codes). This shares the adapter with the app, and some commands change it: ATZ resets it, 04 clears the car's fault codes.",
            "POST",
            "/send-raw",
            SendRaw,
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "command": { "type": "string", "description": "The command without a carriage return, e.g. 010C or ATI." }
                  },
                  "required": ["command"]
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "emulator",
            "The emulated car the app is talking to: vehicle, every parameter it answers with its PID, value, unit and range, the stored, pending and permanent fault codes, the MIL lamp, and the driving scenario. Needs the emulator (AddShinyObdDevFlow with UseEmulator, or the app's own AddObdEmulator).",
            "GET",
            "/emulator",
            request => OnEmulator(state => DevFlowResponse.Json(GetEmulator(state, request.GetString("contains")))),
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "contains": { "type": "string", "description": "Only parameters whose name contains this text." }
                  }
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "set_value",
            "Sets what the emulated car reports for one parameter, live on the app's next request. Name the parameter by its PID (0C or 010C) or its name (Engine RPM, Vehicle speed, Coolant temperature). Numbers are in the unit the emulator tool lists; text parameters (VIN) take text and hex parameters take bytes. raw replaces the reply bytes outright, e.g. to send a malformed answer.",
            "POST",
            "/set-value",
            SetValue,
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "parameter": { "type": "string", "description": "PID (0C, 010C, 0902) or name." },
                    "value": { "type": ["string", "number"], "description": "The new value." },
                    "raw": { "type": "string", "description": "Hex bytes that replace the reply's data. Empty string removes an override." },
                    "supported": { "type": "boolean", "description": "Whether the car answers this PID at all." }
                  },
                  "required": ["parameter"]
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "set_dtcs",
            "Sets the emulated car's diagnostic trouble codes (P0301, C0035, B1234, U0100). Each list given replaces that list; omitted lists are kept. The MIL lamp follows the stored codes unless milOn is given. engineOff makes every OBD request answer UNABLE TO CONNECT, as an adapter does with the ignition off.",
            "POST",
            "/set-dtcs",
            SetDtcs,
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "stored": { "type": "array", "items": { "type": "string" }, "description": "Confirmed codes (mode 03)." },
                    "pending": { "type": "array", "items": { "type": "string" }, "description": "Pending codes (mode 07)." },
                    "permanent": { "type": "array", "items": { "type": "string" }, "description": "Permanent codes (mode 0A)." },
                    "milOn": { "type": "boolean", "description": "Check-engine lamp." },
                    "engineOff": { "type": "boolean", "description": "Answer UNABLE TO CONNECT to every OBD request, as with the ignition off." }
                  }
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "start_scenario",
            "Starts a driving scenario that moves the emulated car's speed, RPM, load, temperatures and fuel five times a second, so the app sees a realistic drive. Names are listed by the emulator tool (Warm idle, City driving, Busy highway, Mixed commute).",
            "POST",
            "/start-scenario",
            StartScenario,
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "name": { "type": "string", "description": "The scenario. Omit for the one already selected." }
                  }
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "stop_scenario",
            "Stops the driving scenario. Values stay where the drive left them.",
            "POST",
            "/stop-scenario",
            _ => OnScenarioPlayer(player => player.Stop(), "Stopped"),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "clear",
            "Empties the plugin's exchange feed and counters. The adapter and the app are not affected.",
            "POST",
            "/clear",
            _ =>
            {
                recorder.Clear();
                return Task.FromResult(DevFlowResponse.Ok("Cleared"));
            },
            annotations: Tool.Housekeeping(Category));

        builder.MapStream(
            "exchanges",
            "Every command the app sends to the OBD adapter as its reply arrives, plus connects and disconnects: command, reply, duration, outcome, error, and whether the app or the plugin sent it.",
            recorder.Events,
            ["kind", "command", "response", "durationMs", "outcome", "source"]);
    }

    /// <inheritdoc />
    protected override Task StartAsync(IDevFlowExtensionContext context, CancellationToken cancellationToken)
    {
        if (recorder.Options.UseEmulator)
            return Task.CompletedTask;

        var transport = TryGet<IObdTransport>();
        if (transport is null)
        {
            context.Logger.LogWarning(
                "No IObdTransport is registered. Call AddShinyObdDevFlow after AddShinyObdBluetoothLE, AddShinyObdWifi or AddShinyObdSerial, or turn on UseEmulator.");
        }
        else if (transport is not DevFlowObdTransport)
        {
            context.Logger.LogWarning(
                "The app's IObdTransport ({Implementation}) was registered after AddShinyObdDevFlow, so its commands are not recorded. Call AddShinyObdDevFlow after the transport registration.",
                transport.GetType().Name);
        }
        return Task.CompletedTask;
    }

    internal ObdStatus GetStatus()
    {
        var transport = TryGet<IObdTransport>();
        var connection = TryGet<IObdConnection>();
        var obd = connection as ObdConnection;

        string? warning = null;
        if (transport is null && recorder.TransportError is null)
            warning = "No IObdTransport is registered. Call AddShinyObdDevFlow after AddShinyObdBluetoothLE, AddShinyObdWifi or AddShinyObdSerial, or set UseEmulator.";
        else if (transport is not null and not DevFlowObdTransport)
            warning = "The transport was registered after AddShinyObdDevFlow, so commands are not recorded. Call AddShinyObdDevFlow after the transport registration.";

        return new ObdStatus(
            recorder.Options.UseEmulator,
            transport is DevFlowObdTransport wrapped ? Describe.TypeName(wrapped.Inner.GetType()) : transport is null ? null : Describe.TypeName(transport.GetType()),
            transport is DevFlowObdTransport,
            recorder.TransportError,
            connection?.IsConnected ?? transport?.IsConnected ?? false,
            obd?.DetectedAdapter?.RawIdentifier,
            obd?.DetectedAdapter?.Type.ToString(),
            obd?.Protocol,
            obd?.NegotiatedProtocol,
            TryGet<ObdEmulatorState>() is not null,
            recorder.CommandCount,
            recorder.ErrorCount,
            recorder.LastCommandAt,
            warning);
    }

    IReadOnlyList<JsonElement> GetExchanges(DevFlowRequest request)
    {
        var contains = request.GetString("contains");
        var outcome = request.GetString("outcome");
        var source = request.GetString("source");
        var limit = Math.Clamp(request.GetInt("limit", 50), 1, recorder.Events.Capacity);

        return recorder.Events.Read(0, recorder.Events.Capacity).Events
            .Select(e => e.Data)
            .Where(e => Text(e, "kind") == "command")
            .Where(e => Text(e, "command").Matches(contains))
            .Where(e => outcome is null || string.Equals(Text(e, "outcome"), outcome, StringComparison.OrdinalIgnoreCase))
            .Where(e => source is null || string.Equals(Text(e, "source"), source, StringComparison.OrdinalIgnoreCase))
            .Reverse()
            .Take(limit)
            .ToList();
    }

    async Task<DevFlowResponse> SendRaw(DevFlowRequest request)
    {
        var command = request.GetString("command")?.Trim();
        if (command is null)
            return DevFlowResponse.Error("command is required, e.g. 010C or ATI.");

        IObdConnection? connection;
        IObdTransport? transport;
        try
        {
            connection = services.GetService<IObdConnection>();
            transport = services.GetService<IObdTransport>();
        }
        catch (Exception ex)
        {
            return DevFlowResponse.Error($"The OBD transport could not be created: {ex.Message}", 409, ex.GetType().Name);
        }

        if (connection is null && transport is null)
            return DevFlowResponse.Error("Shiny.Obd is not registered in the app.", 409);
        if (!(connection?.IsConnected ?? transport!.IsConnected))
            return DevFlowResponse.Error("The app is not connected to an OBD adapter. Connect from the app first.", 409);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(request.CancellationToken);
        timeout.CancelAfter(CommandTimeout);
        using var _ = ObdDevFlowRecorder.ToolScope();
        try
        {
            var response = connection is not null
                ? await connection.SendRaw(command, timeout.Token).ConfigureAwait(false)
                : await transport!.Send(command + "\r", timeout.Token).ConfigureAwait(false);
            return DevFlowResponse.Json(new { command, response });
        }
        catch (OperationCanceledException) when (!request.CancellationToken.IsCancellationRequested)
        {
            return DevFlowResponse.Error($"The adapter did not answer {command} within {CommandTimeout.TotalSeconds:0} seconds.", 504);
        }
        catch (ObdException ex)
        {
            return DevFlowResponse.Error(ex.Message, 502, ex.GetType().Name);
        }
    }

    Task<DevFlowResponse> SetValue(DevFlowRequest request) => OnEmulator(async state =>
    {
        var key = request.GetString("parameter");
        if (key is null)
            return DevFlowResponse.Error("parameter is required: a PID such as 0C or a name such as Engine RPM.");

        var matches = FindParameters(state, key);
        if (matches.Count == 0)
            return DevFlowResponse.NotFound($"The emulator has no parameter '{key}'. The emulator tool lists them.");
        if (matches.Count > 1)
            return DevFlowResponse.Error($"'{key}' matches {string.Join(", ", matches.Select(p => p.Name))}. Use the PID or the full name.");

        var parameter = matches[0];
        var value = request.GetString("value");
        var raw = request.GetParameter("raw");
        var supported = request.GetString("supported") is { } s && bool.TryParse(s, out var b) ? b : (bool?)null;

        double number = 0;
        if (value is not null)
        {
            switch (parameter.Kind)
            {
                case ObdValueKind.Derived:
                    return DevFlowResponse.Error($"{parameter.Name} is derived from the fault codes and MIL; use set_dtcs, or raw to override its bytes.");
                case ObdValueKind.Number:
                    if (!double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out number))
                        return DevFlowResponse.Error($"{parameter.Name} takes a number in {parameter.Unit ?? "its unit"}.");
                    if (number < parameter.Minimum || number > parameter.Maximum)
                        return DevFlowResponse.Error($"{parameter.Name} must be between {parameter.Minimum} and {parameter.Maximum} {parameter.Unit}. Use raw for an out-of-range reply.");
                    break;
                case ObdValueKind.Hex:
                    if (!ObdParameter.TryParseHex(value, out _))
                        return DevFlowResponse.Error($"{parameter.Name} takes hex bytes, e.g. \"02 00\".");
                    break;
            }
        }
        if (!string.IsNullOrEmpty(raw) && !ObdParameter.TryParseHex(raw, out _))
            return DevFlowResponse.Error("raw must be hex bytes, e.g. \"1A F8\".");

        await OnEmulatorThread(() =>
        {
            if (value is not null)
            {
                switch (parameter.Kind)
                {
                    case ObdValueKind.Number: parameter.Number = number; break;
                    case ObdValueKind.Text: parameter.Text = value; break;
                    case ObdValueKind.Hex: parameter.Hex = value; break;
                }
            }
            if (raw is not null)
                parameter.RawOverride = raw;
            if (supported is { } on)
                parameter.IsSupported = on;
        }).ConfigureAwait(false);

        return DevFlowResponse.Json(DescribeParameter(parameter));
    });

    Task<DevFlowResponse> SetDtcs(DevFlowRequest request) => OnEmulator(async state =>
    {
        var lists = new Dictionary<string, IReadOnlyList<string>?>();
        foreach (var name in new[] { "stored", "pending", "permanent" })
        {
            var (codes, error) = ReadCodes(request, name);
            if (error is not null)
                return DevFlowResponse.Error(error);
            lists[name] = codes;
        }
        var milOn = ReadBool(request, "milOn");
        var engineOff = ReadBool(request, "engineOff");

        await OnEmulatorThread(() =>
        {
            Replace(state.StoredDtcs, lists["stored"]);
            Replace(state.PendingDtcs, lists["pending"]);
            Replace(state.PermanentDtcs, lists["permanent"]);
            if (milOn is { } mil)
                state.MilOn = mil;
            else if (lists["stored"] is not null)
                state.MilOn = state.StoredDtcs.Count > 0;
            if (engineOff is { } off)
                state.EngineOff = off;
            state.RefreshDerived();
        }).ConfigureAwait(false);

        return DevFlowResponse.Json(new
        {
            stored = state.StoredDtcs.ToList(),
            pending = state.PendingDtcs.ToList(),
            permanent = state.PermanentDtcs.ToList(),
            milOn = state.MilOn,
            engineOff = state.EngineOff
        });
    });

    Task<DevFlowResponse> StartScenario(DevFlowRequest request) => OnEmulator(async _ =>
    {
        var player = services.GetRequiredService<DrivingScenarioPlayer>();
        var name = request.GetString("name");
        DrivingScenario? scenario = null;
        if (name is not null)
        {
            scenario = player.Scenarios.FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                ?? player.Scenarios.FirstOrDefault(s => s.Name.Contains(name, StringComparison.OrdinalIgnoreCase));
            if (scenario is null)
                return DevFlowResponse.NotFound($"No scenario '{name}'. Scenarios: {string.Join(", ", player.Scenarios.Select(s => s.Name))}.");
        }

        await OnEmulatorThread(() =>
        {
            if (scenario is not null)
                player.Scenario = scenario;
            player.Start();
        }).ConfigureAwait(false);

        return DevFlowResponse.Json(DescribeScenario(player));
    });

    Task<DevFlowResponse> OnScenarioPlayer(Action<DrivingScenarioPlayer> action, string message) => OnEmulator(async _ =>
    {
        var player = services.GetRequiredService<DrivingScenarioPlayer>();
        await OnEmulatorThread(() => action(player)).ConfigureAwait(false);
        return DevFlowResponse.Ok(message);
    });

    Task<DevFlowResponse> OnEmulator(Func<ObdEmulatorState, DevFlowResponse> handler)
        => OnEmulator(state => Task.FromResult(handler(state)));

    async Task<DevFlowResponse> OnEmulator(Func<ObdEmulatorState, Task<DevFlowResponse>> handler)
    {
        var state = TryGet<ObdEmulatorState>();
        if (state is null)
            return DevFlowResponse.Error("No OBD emulator is registered. Use AddShinyObdDevFlow(o => o.UseEmulator = true), or the app's own AddObdEmulator().", 409);
        return await handler(state).ConfigureAwait(false);
    }

    /// <summary>
    /// Emulator state raises PropertyChanged into whatever UI binds to it, so changes go through the
    /// emulator's dispatcher, which runs them on the thread that registered it.
    /// </summary>
    async Task OnEmulatorThread(Action action)
    {
        var dispatcher = TryGet<IObdEmulatorDispatcher>();
        if (dispatcher is null)
        {
            action();
            return;
        }

        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dispatcher.Invoke(() =>
        {
            try
            {
                action();
                done.TrySetResult();
            }
            catch (Exception ex)
            {
                done.TrySetException(ex);
            }
        });
        await done.Task.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
    }

    EmulatorInfo GetEmulator(ObdEmulatorState state, string? contains)
    {
        var player = TryGet<DrivingScenarioPlayer>();
        return new EmulatorInfo(
            state.Vehicle.Name,
            state.Vehicle.Vin,
            state.Vehicles.Select(v => v.Name).ToList(),
            state.AdapterIdentifier,
            state.MilOn,
            state.EngineOff,
            state.StoredDtcs.ToList(),
            state.PendingDtcs.ToList(),
            state.PermanentDtcs.ToList(),
            player is null ? null : DescribeScenario(player),
            player?.Scenarios.Select(s => s.Name).ToList() ?? [],
            state.Parameters.Where(p => p.Name.Matches(contains)).Select(DescribeParameter).ToList());
    }

    static ParameterInfo DescribeParameter(ObdParameter p) => new(
        p.Name,
        p.Request,
        p.Kind.ToString().ToLowerInvariant(),
        p.Unit,
        p.Kind == ObdValueKind.Number ? p.Minimum : null,
        p.Kind == ObdValueKind.Number ? p.Maximum : null,
        p.Kind switch
        {
            ObdValueKind.Number => p.Number.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ObdValueKind.Text => p.Text,
            ObdValueKind.Hex => p.Hex,
            _ => null
        },
        string.IsNullOrEmpty(p.RawOverride) ? null : p.RawOverride,
        p.IsSupported,
        SafeReadback(p));

    static ScenarioInfo DescribeScenario(DrivingScenarioPlayer player) => new(
        player.Scenario?.Name,
        player.IsRunning,
        player.StepLabel,
        player.ElapsedLabel,
        player.Laps,
        Math.Round(player.SpeedKph, 1),
        Math.Round(player.Rpm),
        player.GearLabel);

    static string? SafeReadback(ObdParameter parameter)
    {
        try
        {
            return parameter.Readback;
        }
        catch
        {
            return null;
        }
    }

    static List<ObdParameter> FindParameters(ObdEmulatorState state, string key)
    {
        var hex = key.Replace(" ", "");
        if (hex.Length is 2 or 4 && ObdParameter.TryParseHex(hex, out var bytes))
        {
            // Two characters is a mode 01 PID; four is mode and PID.
            var (mode, pid) = bytes.Length == 1 ? ((byte)0x01, bytes[0]) : (bytes[0], bytes[1]);
            if (state.Find(mode, pid) is { } byPid)
                return [byPid];
        }

        var exact = state.Parameters.Where(p => p.Name.Equals(key, StringComparison.OrdinalIgnoreCase)).ToList();
        return exact.Count > 0 ? exact : state.Parameters.Where(p => p.Name.Contains(key, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    static (IReadOnlyList<string>? Codes, string? Error) ReadCodes(DevFlowRequest request, string name)
    {
        var text = request.GetParameter(name);
        if (text is null)
            return (null, null);

        List<string> codes;
        try
        {
            codes = text.TrimStart().StartsWith('[')
                ? JsonSerializer.Deserialize<List<string>>(text) ?? []
                : text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        }
        catch (JsonException)
        {
            return (null, $"{name} must be a list of codes such as [\"P0301\"].");
        }

        codes = codes.Select(c => c.Trim().ToUpperInvariant()).ToList();
        var invalid = codes.Where(c => !ObdEmulatorState.TryEncodeDtc(c, out _, out _)).ToList();
        return invalid.Count > 0
            ? (null, $"Not valid trouble codes: {string.Join(", ", invalid)}. A code is a letter P, C, B or U and four hex digits, the first 0-3, e.g. P0301.")
            : (codes, null);
    }

    static bool? ReadBool(DevFlowRequest request, string name)
        => request.GetString(name) is { } text && bool.TryParse(text, out var value) ? value : null;

    static void Replace(System.Collections.ObjectModel.ObservableCollection<string> target, IReadOnlyList<string>? codes)
    {
        if (codes is null)
            return;
        target.Clear();
        foreach (var code in codes)
            target.Add(code);
    }

    static string? Text(JsonElement element, string property)
        => element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    T? TryGet<T>() where T : class
    {
        try
        {
            return services.GetService<T>();
        }
        catch (Exception ex)
        {
            if (typeof(T) == typeof(IObdTransport))
                recorder.TransportError = Describe.Error(ex);
            return null;
        }
    }
}

/// <summary>Result of the <c>status</c> tool.</summary>
/// <param name="Emulator">True when the plugin replaced the app's transport with the in-process emulator.</param>
/// <param name="Transport">The transport type the app's commands go through.</param>
/// <param name="Recording">True when the transport is wrapped, so commands are recorded.</param>
/// <param name="TransportError">Why the transport could not be created, if it failed.</param>
/// <param name="Connected">Whether the app is connected to the adapter.</param>
/// <param name="Adapter">What the adapter answered to ATI, e.g. ELM327 v1.5.</param>
/// <param name="AdapterType">Elm327, ObdLink or Unknown.</param>
/// <param name="Protocol">The protocol the app pinned, if any.</param>
/// <param name="NegotiatedProtocol">The protocol the adapter reports it is on.</param>
/// <param name="EmulatorAvailable">True when the emulator tools work.</param>
/// <param name="Commands">Commands recorded.</param>
/// <param name="Errors">Commands, connects and disconnects that failed in the transport.</param>
/// <param name="LastCommandAt">When the last command was sent.</param>
/// <param name="Warning">A registration problem, if any.</param>
public sealed record ObdStatus(
    bool Emulator,
    string? Transport,
    bool Recording,
    string? TransportError,
    bool Connected,
    string? Adapter,
    string? AdapterType,
    string? Protocol,
    string? NegotiatedProtocol,
    bool EmulatorAvailable,
    int Commands,
    int Errors,
    DateTimeOffset? LastCommandAt,
    string? Warning);

/// <summary>Result of the <c>emulator</c> tool.</summary>
public sealed record EmulatorInfo(
    string Vehicle,
    string Vin,
    IReadOnlyList<string> Vehicles,
    string Adapter,
    bool MilOn,
    bool EngineOff,
    IReadOnlyList<string> StoredDtcs,
    IReadOnlyList<string> PendingDtcs,
    IReadOnlyList<string> PermanentDtcs,
    ScenarioInfo? Scenario,
    IReadOnlyList<string> Scenarios,
    IReadOnlyList<ParameterInfo> Parameters);

/// <summary>An emulated parameter.</summary>
/// <param name="Name">The parameter's name.</param>
/// <param name="Pid">Mode and PID in hex, e.g. <c>010C</c>.</param>
/// <param name="Kind"><c>number</c>, <c>text</c>, <c>hex</c> or <c>derived</c>.</param>
/// <param name="Unit">The unit of a number.</param>
/// <param name="Minimum">The lowest number accepted.</param>
/// <param name="Maximum">The highest number accepted.</param>
/// <param name="Value">The current value as text.</param>
/// <param name="Raw">Hex bytes overriding the reply, when set.</param>
/// <param name="Supported">Whether the car answers the PID.</param>
/// <param name="Readback">What a Shiny.Obd client decodes from the current reply.</param>
public sealed record ParameterInfo(
    string Name,
    string Pid,
    string Kind,
    string? Unit,
    double? Minimum,
    double? Maximum,
    string? Value,
    string? Raw,
    bool Supported,
    string? Readback);

/// <summary>The driving scenario's state.</summary>
public sealed record ScenarioInfo(
    string? Name,
    bool Running,
    string Step,
    string Elapsed,
    int Laps,
    double SpeedKph,
    double Rpm,
    string Gear);
