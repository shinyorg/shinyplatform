using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Shiny.Health.MauiDevFlow;

/// <summary>
/// Wraps the app's <see cref="IHealthService"/> and records each read, write, permission request and observed
/// sample. Every call is passed through unchanged, including failures.
/// </summary>
sealed class DevFlowHealthService(IHealthService inner, HealthDevFlowRecorder recorder) : IHealthService
{
    internal IHealthService Inner => inner;

    /// <summary>
    /// Wraps <paramref name="inner"/>, or returns it unwrapped with the reason when this build of the plugin
    /// cannot implement the app's version of the interface (a newer Shiny.Health that added members).
    /// </summary>
    internal static IHealthService TryWrap(IHealthService inner, HealthDevFlowRecorder recorder)
    {
        try
        {
            return Create(inner, recorder);
        }
        catch (TypeLoadException ex)
        {
            recorder.WrapError = $"This version of the plugin cannot wrap the app's IHealthService: {ex.Message}";
            return inner;
        }
    }

    // A separate method so a type load failure surfaces here, inside TryWrap's try, rather than when TryWrap
    // itself is compiled.
    [MethodImpl(MethodImplOptions.NoInlining)]
    static IHealthService Create(IHealthService inner, HealthDevFlowRecorder recorder) => new DevFlowHealthService(inner, recorder);

    public bool IsAvailable => inner.IsAvailable;

    public IAsyncEnumerable<HealthResult> Observe(DataType dataType, TimeSpan? pollingInterval = null, CancellationToken cancelToken = default)
        => Observed(inner.Observe(dataType, pollingInterval, cancelToken), HealthDevFlowRecorder.Source);

    public Task<IEnumerable<(DataType Type, bool Success)>> RequestPermissions(params DataType[] dataTypes)
        => Permissions(PermissionType.Read, dataTypes, () => inner.RequestPermissions(dataTypes));

    public Task<IEnumerable<(DataType Type, bool Success)>> RequestPermissions(PermissionType permissionType, params DataType[] dataTypes)
        => Permissions(permissionType, dataTypes, () => inner.RequestPermissions(permissionType, dataTypes));

    public async Task<IEnumerable<(DataType Type, bool Success)>> RequestPermissions(params (PermissionType Permission, DataType Type)[] permissions)
    {
        var asked = string.Join(", ", permissions.Select(p => $"{p.Type}:{p.Permission}"));
        var started = Stopwatch.GetTimestamp();
        try
        {
            var result = (await inner.RequestPermissions(permissions).ConfigureAwait(false)).ToList();
            recorder.Note("permissions", null, HealthDevFlowRecorder.Source, $"{asked} -> {Granted(result)}", Stopwatch.GetElapsedTime(started));
            return result;
        }
        catch (Exception ex)
        {
            recorder.Note("permissions", null, HealthDevFlowRecorder.Source, asked, Stopwatch.GetElapsedTime(started), ex);
            throw;
        }
    }

    public Task Write(NumericHealthResult result, CancellationToken cancelToken = default)
        => Write(result, () => inner.Write(result, cancelToken));

    public Task Write(BloodPressureResult result, CancellationToken cancelToken = default)
        => Write(result, () => inner.Write(result, cancelToken));

    public Task Write(MenstruationFlowResult result, CancellationToken cancelToken = default)
        => Write(result, () => inner.Write(result, cancelToken));

    public Task Write(SexualActivityResult result, CancellationToken cancelToken = default)
        => Write(result, () => inner.Write(result, cancelToken));

    public Task Write(OvulationTestResult result, CancellationToken cancelToken = default)
        => Write(result, () => inner.Write(result, cancelToken));

    public Task Write(CervicalMucusResult result, CancellationToken cancelToken = default)
        => Write(result, () => inner.Write(result, cancelToken));

    public Task Write(IntermenstrualBleedingResult result, CancellationToken cancelToken = default)
        => Write(result, () => inner.Write(result, cancelToken));

    public Task Write(WorkoutResult result, CancellationToken cancelToken = default)
        => Write(result, () => inner.Write(result, cancelToken));

    public Task Write(NutritionResult result, CancellationToken cancelToken = default)
        => Write(result, () => inner.Write(result, cancelToken));

    public Task<IList<NumericHealthResult>> GetCalories(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Read(DataType.Calories, start, end, interval, () => inner.GetCalories(start, end, interval, cancelToken));

    public Task<IList<NumericHealthResult>> GetDistances(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Read(DataType.Distance, start, end, interval, () => inner.GetDistances(start, end, interval, cancelToken));

    public Task<IList<NumericHealthResult>> GetStepCounts(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Read(DataType.StepCount, start, end, interval, () => inner.GetStepCounts(start, end, interval, cancelToken));

    public Task<IList<NumericHealthResult>> GetAverageHeartRate(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Read(DataType.HeartRate, start, end, interval, () => inner.GetAverageHeartRate(start, end, interval, cancelToken));

    public Task<IList<NumericHealthResult>> GetWeight(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Read(DataType.Weight, start, end, interval, () => inner.GetWeight(start, end, interval, cancelToken));

    public Task<IList<NumericHealthResult>> GetHeight(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Read(DataType.Height, start, end, interval, () => inner.GetHeight(start, end, interval, cancelToken));

    public Task<IList<NumericHealthResult>> GetBodyFatPercentage(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Read(DataType.BodyFatPercentage, start, end, interval, () => inner.GetBodyFatPercentage(start, end, interval, cancelToken));

    public Task<IList<NumericHealthResult>> GetRestingHeartRate(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Read(DataType.RestingHeartRate, start, end, interval, () => inner.GetRestingHeartRate(start, end, interval, cancelToken));

    public Task<IList<NumericHealthResult>> GetOxygenSaturation(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Read(DataType.OxygenSaturation, start, end, interval, () => inner.GetOxygenSaturation(start, end, interval, cancelToken));

    public Task<IList<NumericHealthResult>> GetSleepDuration(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Read(DataType.SleepDuration, start, end, interval, () => inner.GetSleepDuration(start, end, interval, cancelToken));

    public Task<IList<NumericHealthResult>> GetHydration(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Read(DataType.Hydration, start, end, interval, () => inner.GetHydration(start, end, interval, cancelToken));

    public Task<IList<NumericHealthResult>> GetBloodGlucose(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Read(DataType.BloodGlucose, start, end, interval, () => inner.GetBloodGlucose(start, end, interval, cancelToken));

    public Task<IList<NumericHealthResult>> GetBodyTemperature(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Read(DataType.BodyTemperature, start, end, interval, () => inner.GetBodyTemperature(start, end, interval, cancelToken));

    public Task<IList<NumericHealthResult>> GetBasalBodyTemperature(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Read(DataType.BasalBodyTemperature, start, end, interval, () => inner.GetBasalBodyTemperature(start, end, interval, cancelToken));

    public Task<IList<NumericHealthResult>> GetRespiratoryRate(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Read(DataType.RespiratoryRate, start, end, interval, () => inner.GetRespiratoryRate(start, end, interval, cancelToken));

    public Task<IList<NumericHealthResult>> GetVo2Max(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Read(DataType.Vo2Max, start, end, interval, () => inner.GetVo2Max(start, end, interval, cancelToken));

    public Task<IList<NumericHealthResult>> GetHeartRateVariability(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Read(DataType.HeartRateVariability, start, end, interval, () => inner.GetHeartRateVariability(start, end, interval, cancelToken));

    public Task<IList<NumericHealthResult>> GetLeanBodyMass(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Read(DataType.LeanBodyMass, start, end, interval, () => inner.GetLeanBodyMass(start, end, interval, cancelToken));

    public Task<IList<NumericHealthResult>> GetBasalEnergyBurned(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Read(DataType.BasalEnergyBurned, start, end, interval, () => inner.GetBasalEnergyBurned(start, end, interval, cancelToken));

    public Task<IList<NumericHealthResult>> GetActiveEnergyBurned(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Read(DataType.ActiveEnergyBurned, start, end, interval, () => inner.GetActiveEnergyBurned(start, end, interval, cancelToken));

    public Task<IList<NumericHealthResult>> GetFloorsClimbed(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Read(DataType.FloorsClimbed, start, end, interval, () => inner.GetFloorsClimbed(start, end, interval, cancelToken));

    public Task<IList<NumericHealthResult>> GetWheelchairPushes(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Read(DataType.WheelchairPushes, start, end, interval, () => inner.GetWheelchairPushes(start, end, interval, cancelToken));

    public Task<IList<NumericHealthResult>> GetSpeed(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Read(DataType.Speed, start, end, interval, () => inner.GetSpeed(start, end, interval, cancelToken));

    public Task<IList<NumericHealthResult>> GetPower(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Read(DataType.Power, start, end, interval, () => inner.GetPower(start, end, interval, cancelToken));

    public Task<IList<BloodPressureResult>> GetBloodPressure(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Read(DataType.BloodPressure, start, end, interval, () => inner.GetBloodPressure(start, end, interval, cancelToken));

    public Task<IList<MenstruationFlowResult>> GetMenstruationFlow(DateTimeOffset start, DateTimeOffset end, CancellationToken cancelToken = default)
        => Read(DataType.MenstruationFlow, start, end, null, () => inner.GetMenstruationFlow(start, end, cancelToken));

    public Task<IList<SexualActivityResult>> GetSexualActivity(DateTimeOffset start, DateTimeOffset end, CancellationToken cancelToken = default)
        => Read(DataType.SexualActivity, start, end, null, () => inner.GetSexualActivity(start, end, cancelToken));

    public Task<IList<OvulationTestResult>> GetOvulationTests(DateTimeOffset start, DateTimeOffset end, CancellationToken cancelToken = default)
        => Read(DataType.OvulationTest, start, end, null, () => inner.GetOvulationTests(start, end, cancelToken));

    public Task<IList<CervicalMucusResult>> GetCervicalMucus(DateTimeOffset start, DateTimeOffset end, CancellationToken cancelToken = default)
        => Read(DataType.CervicalMucus, start, end, null, () => inner.GetCervicalMucus(start, end, cancelToken));

    public Task<IList<IntermenstrualBleedingResult>> GetIntermenstrualBleeding(DateTimeOffset start, DateTimeOffset end, CancellationToken cancelToken = default)
        => Read(DataType.IntermenstrualBleeding, start, end, null, () => inner.GetIntermenstrualBleeding(start, end, cancelToken));

    public Task<IList<WorkoutResult>> GetWorkouts(DateTimeOffset start, DateTimeOffset end, CancellationToken cancelToken = default)
        => Read(DataType.Workout, start, end, null, () => inner.GetWorkouts(start, end, cancelToken));

    public Task<IList<NutritionResult>> GetNutrition(DateTimeOffset start, DateTimeOffset end, CancellationToken cancelToken = default)
        => Read(DataType.Nutrition, start, end, null, () => inner.GetNutrition(start, end, cancelToken));

    async Task<IList<T>> Read<T>(DataType type, DateTimeOffset start, DateTimeOffset end, Interval? interval, Func<Task<IList<T>>> call)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            var results = await call().ConfigureAwait(false);
            recorder.Read(type, start, end, interval, Stopwatch.GetElapsedTime(started), results as System.Collections.ICollection ?? results?.ToList(), null);
            return results!;
        }
        catch (Exception ex)
        {
            recorder.Read(type, start, end, interval, Stopwatch.GetElapsedTime(started), null, ex);
            throw;
        }
    }

    async Task Write(HealthResult result, Func<Task> call)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            await call().ConfigureAwait(false);
            recorder.Written(result, Stopwatch.GetElapsedTime(started), null);
        }
        catch (Exception ex)
        {
            recorder.Written(result, Stopwatch.GetElapsedTime(started), ex);
            throw;
        }
    }

    async Task<IEnumerable<(DataType Type, bool Success)>> Permissions(PermissionType permission, DataType[] types, Func<Task<IEnumerable<(DataType Type, bool Success)>>> call)
    {
        var asked = string.Join(", ", types.Select(t => $"{t}:{permission}"));
        var started = Stopwatch.GetTimestamp();
        try
        {
            var result = (await call().ConfigureAwait(false)).ToList();
            recorder.Note("permissions", null, HealthDevFlowRecorder.Source, $"{asked} -> {Granted(result)}", Stopwatch.GetElapsedTime(started));
            return result;
        }
        catch (Exception ex)
        {
            recorder.Note("permissions", null, HealthDevFlowRecorder.Source, asked, Stopwatch.GetElapsedTime(started), ex);
            throw;
        }
    }

    // The source is fixed when the observation starts: items arrive later, outside the tool call.
    async IAsyncEnumerable<HealthResult> Observed(IAsyncEnumerable<HealthResult> source, string from, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await foreach (var result in source.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            recorder.Observed(result, from);
            yield return result;
        }
    }

    static string Granted(IEnumerable<(DataType Type, bool Success)> result)
        => string.Join(", ", result.Select(r => $"{r.Type}:{(r.Success ? "granted" : "denied")}"));
}
