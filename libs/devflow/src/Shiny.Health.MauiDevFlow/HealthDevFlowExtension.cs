using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.MauiDevFlow;

namespace Shiny.Health.MauiDevFlow;

/// <summary>
/// DevFlow plugin for Shiny.Health. Registered by
/// <see cref="HealthDevFlowServiceCollectionExtensions.AddShinyHealthDevFlow"/>.
/// </summary>
public sealed class HealthDevFlowExtension(HealthDevFlowRecorder recorder, IServiceProvider services)
    : DevFlowExtension(
        ExtensionNamespace,
        "Shiny.Health: what the app reads from and writes to HealthKit or Health Connect, reads and live observations on demand, and sample injection so an app on a simulator or emulator has health data to show.")
{
    /// <summary>The DevFlow namespace the plugin is served under.</summary>
    public const string ExtensionNamespace = "org.shiny.health";

    const string Category = "health";

    static readonly DataType[] Categorical =
    [
        DataType.MenstruationFlow, DataType.SexualActivity, DataType.OvulationTest, DataType.CervicalMucus,
        DataType.IntermenstrualBleeding, DataType.Workout, DataType.Nutrition
    ];

    readonly ConcurrentDictionary<DataType, Observation> observations = new();
    readonly CancellationTokenSource stopping = new();
    ILogger? logger;

    /// <summary>Tools are published to MCP as <c>ext_health_*</c>.</summary>
    public override string? ToolPrefix => "health";

    static string DataTypeList => string.Join(", ", Enum.GetNames<DataType>());

    /// <inheritdoc />
    protected override void Configure(IDevFlowExtensionBuilder builder)
    {
        builder.MapTool(
            "status",
            "Whether a health store is available (HealthKit, or Health Connect installed), which IHealthService the app uses, whether the app's own calls are recorded, the observations the plugin is running, and how many reads, writes and failures were recorded. Shiny.Health cannot report whether permission was granted; request_permissions asks. Call this first.",
            "GET",
            "/status",
            Tool.Sync(_ => GetStatus()),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "read",
            $"Reads health data for one type over a time range. Numeric types (steps, heart rate, weight…) come back bucketed by minutes, hours or days; record types (workouts, nutrition, cycle tracking) come back as individual records. Defaults to the last 24 hours, hourly. Reading needs read permission, which the platform may report as an empty result rather than an error. Types: {DataTypeList}.",
            "GET",
            "/read",
            Read,
            parameters: Tool.Schema($$"""
                {
                  "type": "object",
                  "properties": {
                    "dataType": { "type": "string", "description": "The data type, e.g. StepCount, HeartRate, Weight, Workout." },
                    "from": { "type": "string", "description": "Start of the range, ISO 8601. Defaults to 24 hours before to." },
                    "to": { "type": "string", "description": "End of the range, ISO 8601. Defaults to now." },
                    "hours": { "type": "number", "description": "Instead of from: this many hours before to." },
                    "interval": { "type": "string", "enum": ["minutes", "hours", "days"], "description": "Bucket size for numeric types. Defaults to hours for up to two days, days beyond." }
                  },
                  "required": ["dataType"]
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "write_sample",
            "Writes one sample to the device's health store (HealthKit on the iOS Simulator, Health Connect on an Android emulator) so the app has data to read. This changes the user's health data; on a real device it is mixed with real data. Needs write permission for the type; call request_permissions first. Numeric types take value in the type's unit (steps count, HeartRate bpm, Weight kg, Height m, Distance m, Calories kcal, BodyFatPercentage and OxygenSaturation 0-100, SleepDuration uses the range only). BloodPressure takes systolic and diastolic; Workout takes workout, energyKilocalories, distanceMeters and title; Nutrition takes name, meal and grams; cycle types take flow, protection, outcome or appearance.",
            "POST",
            "/write-sample",
            WriteSample,
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "dataType": { "type": "string", "description": "The data type, e.g. StepCount, HeartRate, BloodPressure, Workout." },
                    "value": { "type": "number", "description": "The value, for numeric types." },
                    "start": { "type": "string", "description": "Start of the sample, ISO 8601. Defaults to one minute before end." },
                    "end": { "type": "string", "description": "End of the sample, ISO 8601. Defaults to now." },
                    "systolic": { "type": "number" },
                    "diastolic": { "type": "number" },
                    "workout": { "type": "string", "description": "Running, Walking, Cycling, Swimming, Yoga, StrengthTraining…" },
                    "energyKilocalories": { "type": "number" },
                    "distanceMeters": { "type": "number" },
                    "title": { "type": "string" },
                    "name": { "type": "string", "description": "Food name, for Nutrition." },
                    "meal": { "type": "string", "enum": ["Unknown", "Breakfast", "Lunch", "Dinner", "Snack"] },
                    "proteinGrams": { "type": "number" },
                    "carbohydratesGrams": { "type": "number" },
                    "totalFatGrams": { "type": "number" },
                    "fiberGrams": { "type": "number" },
                    "sugarGrams": { "type": "number" },
                    "sodiumGrams": { "type": "number" },
                    "cholesterolGrams": { "type": "number" },
                    "flow": { "type": "string", "enum": ["Unspecified", "None", "Light", "Medium", "Heavy"] },
                    "isCycleStart": { "type": "boolean" },
                    "protection": { "type": "string", "enum": ["Unspecified", "Protected", "Unprotected"] },
                    "outcome": { "type": "string", "enum": ["Inconclusive", "Positive", "High", "Negative"] },
                    "appearance": { "type": "string", "enum": ["Unspecified", "Dry", "Sticky", "Creamy", "Watery", "EggWhite"] }
                  },
                  "required": ["dataType"]
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "request_permissions",
            "Asks the user for health permissions through the app, showing the system permission sheet, and returns what was granted. On a simulator or emulator someone (or an agent driving the UI) has to answer the sheet. Use it before read or write_sample when they come back empty or fail.",
            "POST",
            "/request-permissions",
            RequestPermissions,
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "dataTypes": { "type": "array", "items": { "type": "string" }, "description": "The data types, e.g. [\"StepCount\", \"HeartRate\"]." },
                    "access": { "type": "string", "enum": ["read", "write", "readwrite"], "description": "Defaults to readwrite." }
                  },
                  "required": ["dataTypes"]
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "observe_start",
            "Starts watching one data type for new samples; each one appears in the events stream as it is recorded, including samples written with write_sample or by other apps. Only samples added after this call are reported. Runs until observe_stop or the app stops.",
            "POST",
            "/observe-start",
            ObserveStart,
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "dataType": { "type": "string", "description": "The data type to watch." },
                    "pollingSeconds": { "type": "number", "description": "How often Health Connect is polled on Android. Default 5. Ignored on iOS." }
                  },
                  "required": ["dataType"]
                }
                """),
            annotations: Tool.Housekeeping(Category));

        builder.MapTool(
            "observe_stop",
            "Stops watching a data type, or every type the plugin is watching when dataType is omitted. Observations the app runs itself are not affected.",
            "POST",
            "/observe-stop",
            ObserveStop,
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "dataType": { "type": "string", "description": "The data type. Omit to stop all." }
                  }
                }
                """),
            annotations: Tool.Housekeeping(Category));

        builder.MapTool(
            "clear",
            "Empties the plugin's events feed and counters. Health data and running observations are not affected.",
            "POST",
            "/clear",
            _ =>
            {
                recorder.Clear();
                return Task.FromResult(DevFlowResponse.Ok("Cleared"));
            },
            annotations: Tool.Housekeeping(Category));

        builder.MapStream(
            "events",
            "Health store activity as it happens: reads with the range and a count, total and average; writes and observed samples with their values; permission requests and what was granted; observations starting and stopping. Source says whether the app or the plugin made the call.",
            recorder.Events,
            ["kind", "dataType", "source", "count", "total", "outcome", "error"]);
    }

    /// <inheritdoc />
    protected override Task StartAsync(IDevFlowExtensionContext context, CancellationToken cancellationToken)
    {
        logger = context.Logger;
        if (recorder.Options.CaptureAppCalls && TryResolve() is { } service and not DevFlowHealthService)
        {
            context.Logger.LogWarning(
                "The app's IHealthService ({Implementation}) was registered after AddShinyHealthDevFlow, so the app's own health calls are not recorded. Call AddShinyHealthDevFlow after AddHealthIntegration.",
                service.GetType().Name);
        }
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    protected override Task StopAsync(CancellationToken cancellationToken)
    {
        stopping.Cancel();
        return Task.CompletedTask;
    }

    internal HealthStatus GetStatus()
    {
        var registered = TryResolve();
        bool? available = null;
        string? availabilityError = null;
        try
        {
            available = registered?.IsAvailable;
        }
        catch (Exception ex)
        {
            availabilityError = Describe.Error(ex);
        }

        string? warning = null;
        if (registered is null)
            warning = "No IHealthService is registered. Call AddHealthIntegration (it registers one on iOS and Android only).";
        else if (recorder.Options.CaptureAppCalls && registered is not DevFlowHealthService)
            warning = recorder.WrapError ?? "The app's IHealthService was registered after AddShinyHealthDevFlow, so the app's own calls are not recorded. Call AddShinyHealthDevFlow after AddHealthIntegration.";

        return new HealthStatus(
            registered is not null,
            registered is DevFlowHealthService wrapped ? Describe.TypeName(wrapped.Inner.GetType()) : registered is null ? null : Describe.TypeName(registered.GetType()),
            available,
            availabilityError,
            registered is DevFlowHealthService,
            observations.Values.Select(o => new ObservationInfo(o.DataType, o.StartedAt, o.Received)).ToList(),
            recorder.ReadCount,
            recorder.WriteCount,
            recorder.ErrorCount,
            recorder.Options.CaptureValues,
            warning);
    }

    async Task<DevFlowResponse> Read(DevFlowRequest request)
    {
        if (ParseType(request) is not { } type)
            return UnknownType(request);
        if (Service() is not { } health)
            return NotRegistered();

        var to = ParseDate(request.GetString("to")) ?? DateTimeOffset.Now;
        var from = ParseDate(request.GetString("from"))
            ?? (double.TryParse(request.GetString("hours"), NumberStyles.Float, CultureInfo.InvariantCulture, out var hours) ? to.AddHours(-hours) : to.AddDays(-1));
        if (from >= to)
            return DevFlowResponse.Error("from must be before to.");

        Interval interval;
        if (request.GetString("interval") is { } text)
        {
            if (!Enum.TryParse(text, ignoreCase: true, out interval))
                return DevFlowResponse.Error("interval must be minutes, hours or days.");
        }
        else
        {
            interval = to - from <= TimeSpan.FromDays(2) ? Interval.Hours : Interval.Days;
        }

        using var _ = HealthDevFlowRecorder.ToolScope();
        try
        {
            var results = await ReadAsync(health, type, from, to, interval, request.CancellationToken).ConfigureAwait(false);
            return DevFlowResponse.Json(new
            {
                dataType = type,
                from,
                to,
                interval = Categorical.Contains(type) ? (Interval?)null : interval,
                count = results.Count,
                results
            });
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return DevFlowResponse.Error($"Reading {type} failed: {ex.Message}", 502, ex.GetType().Name);
        }
    }

    async Task<DevFlowResponse> WriteSample(DevFlowRequest request)
    {
        if (ParseType(request) is not { } type)
            return UnknownType(request);
        if (Service() is not { } health)
            return NotRegistered();

        var end = ParseDate(request.GetString("end")) ?? DateTimeOffset.Now;
        var start = ParseDate(request.GetString("start")) ?? end.AddMinutes(-1);
        if (start > end)
            return DevFlowResponse.Error("start must not be after end.");

        HealthResult sample;
        try
        {
            sample = BuildSample(request, type, start, end);
        }
        catch (ArgumentException ex)
        {
            return DevFlowResponse.Error(ex.Message);
        }

        using var _ = HealthDevFlowRecorder.ToolScope();
        try
        {
            await (sample switch
            {
                NumericHealthResult r => health.Write(r, request.CancellationToken),
                BloodPressureResult r => health.Write(r, request.CancellationToken),
                MenstruationFlowResult r => health.Write(r, request.CancellationToken),
                SexualActivityResult r => health.Write(r, request.CancellationToken),
                OvulationTestResult r => health.Write(r, request.CancellationToken),
                CervicalMucusResult r => health.Write(r, request.CancellationToken),
                IntermenstrualBleedingResult r => health.Write(r, request.CancellationToken),
                WorkoutResult r => health.Write(r, request.CancellationToken),
                NutritionResult r => health.Write(r, request.CancellationToken),
                _ => throw new NotSupportedException()
            }).ConfigureAwait(false);
            return DevFlowResponse.Json(new { written = sample });
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return DevFlowResponse.Error($"Writing {type} failed: {ex.Message}. Write permission may be missing; call request_permissions.", 502, ex.GetType().Name);
        }
    }

    async Task<DevFlowResponse> RequestPermissions(DevFlowRequest request)
    {
        var text = request.GetParameter("dataTypes") ?? request.GetParameter("dataType");
        if (text is null)
            return DevFlowResponse.Error("dataTypes is required, e.g. [\"StepCount\"].");

        List<string> names;
        try
        {
            names = text.TrimStart().StartsWith('[')
                ? JsonSerializer.Deserialize<List<string>>(text) ?? []
                : text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        }
        catch (JsonException)
        {
            return DevFlowResponse.Error("dataTypes must be a list of data types.");
        }

        var types = new List<DataType>();
        foreach (var name in names)
        {
            if (ParseType(name) is not { } type)
                return DevFlowResponse.Error($"Unknown data type '{name}'. Types: {DataTypeList}.");
            types.Add(type);
        }

        var access = (request.GetString("access") ?? "readwrite").ToLowerInvariant() switch
        {
            "read" => PermissionType.Read,
            "write" => PermissionType.Write,
            "readwrite" or "read_write" or "both" => PermissionType.ReadWrite,
            _ => (PermissionType?)null
        };
        if (access is null)
            return DevFlowResponse.Error("access must be read, write or readwrite.");
        if (Service() is not { } health)
            return NotRegistered();

        using var _ = HealthDevFlowRecorder.ToolScope();
        try
        {
            var result = await health.RequestPermissions(access.Value, [.. types]).ConfigureAwait(false);
            return DevFlowResponse.Json(result.Select(r => new { dataType = r.Type, granted = r.Success }).ToList());
        }
        catch (Exception ex)
        {
            return DevFlowResponse.Error($"The permission request failed: {ex.Message}", 502, ex.GetType().Name);
        }
    }

    Task<DevFlowResponse> ObserveStart(DevFlowRequest request)
    {
        if (ParseType(request) is not { } type)
            return Task.FromResult(UnknownType(request));
        if (Service() is not { } health)
            return Task.FromResult(NotRegistered());
        if (observations.ContainsKey(type))
            return Task.FromResult(DevFlowResponse.Error($"{type} is already being observed. observe_stop it first.", 409));

        var polling = double.TryParse(request.GetString("pollingSeconds"), NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) && seconds > 0
            ? TimeSpan.FromSeconds(seconds)
            : recorder.Options.ObservePollingInterval;

        var observation = new Observation(type, CancellationTokenSource.CreateLinkedTokenSource(stopping.Token));
        if (!observations.TryAdd(type, observation))
            return Task.FromResult(DevFlowResponse.Error($"{type} is already being observed.", 409));

        // The scope flows into the background loop, so the observed samples are marked as the plugin's.
        using (HealthDevFlowRecorder.ToolScope())
            _ = Task.Run(() => RunObservation(health, observation, polling));

        recorder.Note("observe_started", type, "devflow", $"polling every {polling.TotalSeconds:0.#} s on Android");
        return Task.FromResult(DevFlowResponse.Ok($"Observing {type}"));
    }

    Task<DevFlowResponse> ObserveStop(DevFlowRequest request)
    {
        var text = request.GetString("dataType");
        if (text is not null && ParseType(text) is null)
            return Task.FromResult(DevFlowResponse.Error($"Unknown data type '{text}'. Types: {DataTypeList}."));

        var stopped = new List<DataType>();
        foreach (var observation in observations.Values.ToList())
        {
            if (text is not null && observation.DataType != ParseType(text))
                continue;
            observation.Cancel.Cancel();
            stopped.Add(observation.DataType);
        }
        if (text is not null && stopped.Count == 0)
            return Task.FromResult(DevFlowResponse.NotFound($"{text} is not being observed."));
        return Task.FromResult(DevFlowResponse.Json(new { stopped }));
    }

    async Task RunObservation(IHealthService health, Observation observation, TimeSpan polling)
    {
        try
        {
            await foreach (var _ in health.Observe(observation.DataType, polling, observation.Cancel.Token).ConfigureAwait(false))
                Interlocked.Increment(ref observation.Received);
            recorder.Note("observe_stopped", observation.DataType, "devflow", "the health store ended the observation");
        }
        catch (OperationCanceledException) when (observation.Cancel.IsCancellationRequested)
        {
            recorder.Note("observe_stopped", observation.DataType, "devflow", null);
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Observing {DataType} failed", observation.DataType);
            recorder.Note("observe_failed", observation.DataType, "devflow", null, null, ex);
        }
        finally
        {
            observations.TryRemove(observation.DataType, out _);
            observation.Cancel.Dispose();
        }
    }

    static async Task<System.Collections.IList> ReadAsync(IHealthService health, DataType type, DateTimeOffset from, DateTimeOffset to, Interval interval, CancellationToken ct) => type switch
    {
        DataType.StepCount => (System.Collections.IList)await health.GetStepCounts(from, to, interval, ct),
        DataType.HeartRate => (System.Collections.IList)await health.GetAverageHeartRate(from, to, interval, ct),
        DataType.Calories => (System.Collections.IList)await health.GetCalories(from, to, interval, ct),
        DataType.Distance => (System.Collections.IList)await health.GetDistances(from, to, interval, ct),
        DataType.Weight => (System.Collections.IList)await health.GetWeight(from, to, interval, ct),
        DataType.Height => (System.Collections.IList)await health.GetHeight(from, to, interval, ct),
        DataType.BodyFatPercentage => (System.Collections.IList)await health.GetBodyFatPercentage(from, to, interval, ct),
        DataType.RestingHeartRate => (System.Collections.IList)await health.GetRestingHeartRate(from, to, interval, ct),
        DataType.BloodPressure => (System.Collections.IList)await health.GetBloodPressure(from, to, interval, ct),
        DataType.OxygenSaturation => (System.Collections.IList)await health.GetOxygenSaturation(from, to, interval, ct),
        DataType.SleepDuration => (System.Collections.IList)await health.GetSleepDuration(from, to, interval, ct),
        DataType.Hydration => (System.Collections.IList)await health.GetHydration(from, to, interval, ct),
        DataType.MenstruationFlow => (System.Collections.IList)await health.GetMenstruationFlow(from, to, ct),
        DataType.BloodGlucose => (System.Collections.IList)await health.GetBloodGlucose(from, to, interval, ct),
        DataType.BodyTemperature => (System.Collections.IList)await health.GetBodyTemperature(from, to, interval, ct),
        DataType.BasalBodyTemperature => (System.Collections.IList)await health.GetBasalBodyTemperature(from, to, interval, ct),
        DataType.RespiratoryRate => (System.Collections.IList)await health.GetRespiratoryRate(from, to, interval, ct),
        DataType.Vo2Max => (System.Collections.IList)await health.GetVo2Max(from, to, interval, ct),
        DataType.HeartRateVariability => (System.Collections.IList)await health.GetHeartRateVariability(from, to, interval, ct),
        DataType.LeanBodyMass => (System.Collections.IList)await health.GetLeanBodyMass(from, to, interval, ct),
        DataType.BasalEnergyBurned => (System.Collections.IList)await health.GetBasalEnergyBurned(from, to, interval, ct),
        DataType.ActiveEnergyBurned => (System.Collections.IList)await health.GetActiveEnergyBurned(from, to, interval, ct),
        DataType.FloorsClimbed => (System.Collections.IList)await health.GetFloorsClimbed(from, to, interval, ct),
        DataType.WheelchairPushes => (System.Collections.IList)await health.GetWheelchairPushes(from, to, interval, ct),
        DataType.Speed => (System.Collections.IList)await health.GetSpeed(from, to, interval, ct),
        DataType.Power => (System.Collections.IList)await health.GetPower(from, to, interval, ct),
        DataType.SexualActivity => (System.Collections.IList)await health.GetSexualActivity(from, to, ct),
        DataType.OvulationTest => (System.Collections.IList)await health.GetOvulationTests(from, to, ct),
        DataType.CervicalMucus => (System.Collections.IList)await health.GetCervicalMucus(from, to, ct),
        DataType.IntermenstrualBleeding => (System.Collections.IList)await health.GetIntermenstrualBleeding(from, to, ct),
        DataType.Workout => (System.Collections.IList)await health.GetWorkouts(from, to, ct),
        DataType.Nutrition => (System.Collections.IList)await health.GetNutrition(from, to, ct),
        _ => throw new NotSupportedException($"Reading {type} is not supported.")
    };

    static HealthResult BuildSample(DevFlowRequest request, DataType type, DateTimeOffset start, DateTimeOffset end)
    {
        double? Number(string name) => request.GetString(name) is { } text
            ? double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : throw new ArgumentException($"{name} must be a number.")
            : null;
        double Required(string name) => Number(name) ?? throw new ArgumentException($"{name} is required for {type}.");
        TEnum Choice<TEnum>(string name, TEnum fallback) where TEnum : struct, Enum => request.GetString(name) is { } text
            ? Enum.TryParse<TEnum>(text.Replace(" ", ""), ignoreCase: true, out var value) ? value : throw new ArgumentException($"{name} must be one of {string.Join(", ", Enum.GetNames<TEnum>())}.")
            : fallback;

        return type switch
        {
            DataType.BloodPressure => new BloodPressureResult(start, end, Required("systolic"), Required("diastolic")),
            DataType.MenstruationFlow => new MenstruationFlowResult(start, end, Choice("flow", MenstrualFlow.Medium), request.GetBool("isCycleStart")),
            DataType.SexualActivity => new SexualActivityResult(start, end, Choice("protection", SexualActivityProtection.Unspecified)),
            DataType.OvulationTest => new OvulationTestResult(start, end, Choice("outcome", OvulationTestOutcome.Negative)),
            DataType.CervicalMucus => new CervicalMucusResult(start, end, Choice("appearance", CervicalMucusAppearance.Unspecified)),
            DataType.IntermenstrualBleeding => new IntermenstrualBleedingResult(start, end),
            DataType.Workout => new WorkoutResult(start, end, Choice("workout", WorkoutType.Other), Number("energyKilocalories"), Number("distanceMeters"), request.GetString("title")),
            DataType.Nutrition => new NutritionResult(
                start, end, Choice("meal", MealType.Unknown), request.GetString("name"), Number("energyKilocalories"),
                Number("proteinGrams"), Number("carbohydratesGrams"), Number("totalFatGrams"), Number("fiberGrams"),
                Number("sugarGrams"), Number("sodiumGrams"), Number("cholesterolGrams")),
            // Sleep is recorded as a span of time asleep; the range is the value.
            DataType.SleepDuration => new NumericHealthResult(type, start, end, Number("value") ?? (end - start).TotalHours),
            _ => new NumericHealthResult(type, start, end, Required("value"))
        };
    }

    /// <summary>
    /// The app's health service for a tool call: the registered wrapper when there is one, or a wrapper made
    /// for the call, so the plugin's own calls are always recorded.
    /// </summary>
    IHealthService? Service() => TryResolve() switch
    {
        null => null,
        DevFlowHealthService wrapped => wrapped,
        var other => DevFlowHealthService.TryWrap(other, recorder)
    };

    IHealthService? TryResolve()
    {
        try
        {
            return services.GetService<IHealthService>();
        }
        catch (Exception ex)
        {
            recorder.WrapError ??= $"The app's IHealthService could not be created: {Describe.Error(ex)}";
            return null;
        }
    }

    static DataType? ParseType(DevFlowRequest request) => request.GetString("dataType") is { } text ? ParseType(text) : null;

    static DataType? ParseType(string text)
    {
        var key = text.Replace("_", "").Replace("-", "").Replace(" ", "");
        if (key.Equals("steps", StringComparison.OrdinalIgnoreCase))
            return DataType.StepCount;
        return Enum.TryParse<DataType>(key, ignoreCase: true, out var type) && Enum.IsDefined(type) ? type : null;
    }

    static DateTimeOffset? ParseDate(string? text)
        => text is not null && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var value) ? value : null;

    static DevFlowResponse UnknownType(DevFlowRequest request) => request.GetString("dataType") is { } text
        ? DevFlowResponse.Error($"Unknown data type '{text}'. Types: {DataTypeList}.")
        : DevFlowResponse.Error($"dataType is required. Types: {DataTypeList}.");

    static DevFlowResponse NotRegistered()
        => DevFlowResponse.Error("No IHealthService is registered in the app. AddHealthIntegration registers one on iOS and Android only.", 409);

    sealed class Observation(DataType dataType, CancellationTokenSource cancel)
    {
        public int Received;
        public DataType DataType { get; } = dataType;
        public CancellationTokenSource Cancel { get; } = cancel;
        public DateTimeOffset StartedAt { get; } = DateTimeOffset.UtcNow;
    }
}

/// <summary>Result of the <c>status</c> tool.</summary>
/// <param name="Registered">Whether the app registered an <see cref="IHealthService"/>.</param>
/// <param name="Implementation">The app's health service type.</param>
/// <param name="Available">Whether the platform health store is available (Health Connect installed on Android).</param>
/// <param name="AvailabilityError">Why availability could not be checked, if it failed.</param>
/// <param name="RecordingAppCalls">True when the app's own calls are recorded.</param>
/// <param name="Observations">Data types the plugin is observing.</param>
/// <param name="Reads">Reads recorded.</param>
/// <param name="Writes">Writes recorded.</param>
/// <param name="Errors">Calls that failed.</param>
/// <param name="CapturingValues">Whether written and observed samples are included in events.</param>
/// <param name="Warning">A registration problem, if any.</param>
public sealed record HealthStatus(
    bool Registered,
    string? Implementation,
    bool? Available,
    string? AvailabilityError,
    bool RecordingAppCalls,
    IReadOnlyList<ObservationInfo> Observations,
    int Reads,
    int Writes,
    int Errors,
    bool CapturingValues,
    string? Warning);

/// <summary>An observation the plugin is running.</summary>
public sealed record ObservationInfo(DataType DataType, DateTimeOffset StartedAt, int Received);
