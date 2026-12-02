using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Shiny.Health;

namespace Shiny.MauiDevFlow.Tests;

/// <summary>
/// An in-memory health store standing in for HealthKit and Health Connect, which have no net10.0
/// implementation. Reads return the stored samples in range, unbucketed; observers see writes as they happen.
/// </summary>
sealed class FakeHealthService : IHealthService
{
    readonly object gate = new();
    readonly List<HealthResult> samples = [];
    readonly List<(DataType Type, ChannelWriter<HealthResult> Writer)> observers = [];

    public bool IsAvailable { get; set; } = true;

    /// <summary>Thrown by every read and write when set.</summary>
    public Exception? Fail { get; set; }

    public List<(PermissionType Permission, DataType Type)> PermissionRequests { get; } = [];

    public HashSet<DataType> Denied { get; } = [];

    public IReadOnlyList<HealthResult> Samples
    {
        get { lock (gate) return [.. samples]; }
    }

    public int ObserverCount
    {
        get { lock (gate) return observers.Count; }
    }

    public void Add(HealthResult sample)
    {
        List<ChannelWriter<HealthResult>> targets;
        lock (gate)
        {
            samples.Add(sample);
            targets = observers.Where(o => o.Type == sample.Type).Select(o => o.Writer).ToList();
        }
        foreach (var writer in targets)
            writer.TryWrite(sample);
    }

    public async IAsyncEnumerable<HealthResult> Observe(DataType dataType, TimeSpan? pollingInterval = null, [EnumeratorCancellation] CancellationToken cancelToken = default)
    {
        var channel = Channel.CreateUnbounded<HealthResult>();
        var entry = (dataType, channel.Writer);
        lock (gate)
            observers.Add(entry);
        try
        {
            await foreach (var item in channel.Reader.ReadAllAsync(cancelToken))
                yield return item;
        }
        finally
        {
            lock (gate)
                observers.Remove(entry);
        }
    }

    public Task<IEnumerable<(DataType Type, bool Success)>> RequestPermissions(params DataType[] dataTypes)
        => RequestPermissions(dataTypes.Select(t => (PermissionType.Read, t)).ToArray());

    public Task<IEnumerable<(DataType Type, bool Success)>> RequestPermissions(PermissionType permissionType, params DataType[] dataTypes)
        => RequestPermissions(dataTypes.Select(t => (permissionType, t)).ToArray());

    public Task<IEnumerable<(DataType Type, bool Success)>> RequestPermissions(params (PermissionType Permission, DataType Type)[] permissions)
    {
        PermissionRequests.AddRange(permissions);
        return Task.FromResult(permissions.Select(p => (p.Type, !Denied.Contains(p.Type))));
    }

    public Task Write(NumericHealthResult result, CancellationToken cancelToken = default) => Store(result);

    public Task Write(BloodPressureResult result, CancellationToken cancelToken = default) => Store(result);

    public Task Write(MenstruationFlowResult result, CancellationToken cancelToken = default) => Store(result);

    public Task Write(SexualActivityResult result, CancellationToken cancelToken = default) => Store(result);

    public Task Write(OvulationTestResult result, CancellationToken cancelToken = default) => Store(result);

    public Task Write(CervicalMucusResult result, CancellationToken cancelToken = default) => Store(result);

    public Task Write(IntermenstrualBleedingResult result, CancellationToken cancelToken = default) => Store(result);

    public Task Write(WorkoutResult result, CancellationToken cancelToken = default) => Store(result);

    public Task Write(NutritionResult result, CancellationToken cancelToken = default) => Store(result);

    public Task<IList<NumericHealthResult>> GetCalories(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Query<NumericHealthResult>(start, end, r => r.Type == DataType.Calories);

    public Task<IList<NumericHealthResult>> GetDistances(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Query<NumericHealthResult>(start, end, r => r.Type == DataType.Distance);

    public Task<IList<NumericHealthResult>> GetStepCounts(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Query<NumericHealthResult>(start, end, r => r.Type == DataType.StepCount);

    public Task<IList<NumericHealthResult>> GetAverageHeartRate(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Query<NumericHealthResult>(start, end, r => r.Type == DataType.HeartRate);

    public Task<IList<NumericHealthResult>> GetWeight(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Query<NumericHealthResult>(start, end, r => r.Type == DataType.Weight);

    public Task<IList<NumericHealthResult>> GetHeight(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Query<NumericHealthResult>(start, end, r => r.Type == DataType.Height);

    public Task<IList<NumericHealthResult>> GetBodyFatPercentage(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Query<NumericHealthResult>(start, end, r => r.Type == DataType.BodyFatPercentage);

    public Task<IList<NumericHealthResult>> GetRestingHeartRate(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Query<NumericHealthResult>(start, end, r => r.Type == DataType.RestingHeartRate);

    public Task<IList<NumericHealthResult>> GetOxygenSaturation(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Query<NumericHealthResult>(start, end, r => r.Type == DataType.OxygenSaturation);

    public Task<IList<NumericHealthResult>> GetSleepDuration(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Query<NumericHealthResult>(start, end, r => r.Type == DataType.SleepDuration);

    public Task<IList<NumericHealthResult>> GetHydration(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Query<NumericHealthResult>(start, end, r => r.Type == DataType.Hydration);

    public Task<IList<NumericHealthResult>> GetBloodGlucose(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Query<NumericHealthResult>(start, end, r => r.Type == DataType.BloodGlucose);

    public Task<IList<NumericHealthResult>> GetBodyTemperature(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Query<NumericHealthResult>(start, end, r => r.Type == DataType.BodyTemperature);

    public Task<IList<NumericHealthResult>> GetBasalBodyTemperature(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Query<NumericHealthResult>(start, end, r => r.Type == DataType.BasalBodyTemperature);

    public Task<IList<NumericHealthResult>> GetRespiratoryRate(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Query<NumericHealthResult>(start, end, r => r.Type == DataType.RespiratoryRate);

    public Task<IList<NumericHealthResult>> GetVo2Max(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Query<NumericHealthResult>(start, end, r => r.Type == DataType.Vo2Max);

    public Task<IList<NumericHealthResult>> GetHeartRateVariability(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Query<NumericHealthResult>(start, end, r => r.Type == DataType.HeartRateVariability);

    public Task<IList<NumericHealthResult>> GetLeanBodyMass(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Query<NumericHealthResult>(start, end, r => r.Type == DataType.LeanBodyMass);

    public Task<IList<NumericHealthResult>> GetBasalEnergyBurned(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Query<NumericHealthResult>(start, end, r => r.Type == DataType.BasalEnergyBurned);

    public Task<IList<NumericHealthResult>> GetActiveEnergyBurned(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Query<NumericHealthResult>(start, end, r => r.Type == DataType.ActiveEnergyBurned);

    public Task<IList<NumericHealthResult>> GetFloorsClimbed(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Query<NumericHealthResult>(start, end, r => r.Type == DataType.FloorsClimbed);

    public Task<IList<NumericHealthResult>> GetWheelchairPushes(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Query<NumericHealthResult>(start, end, r => r.Type == DataType.WheelchairPushes);

    public Task<IList<NumericHealthResult>> GetSpeed(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Query<NumericHealthResult>(start, end, r => r.Type == DataType.Speed);

    public Task<IList<NumericHealthResult>> GetPower(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Query<NumericHealthResult>(start, end, r => r.Type == DataType.Power);

    public Task<IList<BloodPressureResult>> GetBloodPressure(DateTimeOffset start, DateTimeOffset end, Interval interval, CancellationToken cancelToken = default)
        => Query<BloodPressureResult>(start, end, _ => true);

    public Task<IList<MenstruationFlowResult>> GetMenstruationFlow(DateTimeOffset start, DateTimeOffset end, CancellationToken cancelToken = default)
        => Query<MenstruationFlowResult>(start, end, _ => true);

    public Task<IList<SexualActivityResult>> GetSexualActivity(DateTimeOffset start, DateTimeOffset end, CancellationToken cancelToken = default)
        => Query<SexualActivityResult>(start, end, _ => true);

    public Task<IList<OvulationTestResult>> GetOvulationTests(DateTimeOffset start, DateTimeOffset end, CancellationToken cancelToken = default)
        => Query<OvulationTestResult>(start, end, _ => true);

    public Task<IList<CervicalMucusResult>> GetCervicalMucus(DateTimeOffset start, DateTimeOffset end, CancellationToken cancelToken = default)
        => Query<CervicalMucusResult>(start, end, _ => true);

    public Task<IList<IntermenstrualBleedingResult>> GetIntermenstrualBleeding(DateTimeOffset start, DateTimeOffset end, CancellationToken cancelToken = default)
        => Query<IntermenstrualBleedingResult>(start, end, _ => true);

    public Task<IList<WorkoutResult>> GetWorkouts(DateTimeOffset start, DateTimeOffset end, CancellationToken cancelToken = default)
        => Query<WorkoutResult>(start, end, _ => true);

    public Task<IList<NutritionResult>> GetNutrition(DateTimeOffset start, DateTimeOffset end, CancellationToken cancelToken = default)
        => Query<NutritionResult>(start, end, _ => true);

    Task Store(HealthResult result)
    {
        if (Fail is { } fail)
            throw fail;
        Add(result);
        return Task.CompletedTask;
    }

    Task<IList<T>> Query<T>(DateTimeOffset start, DateTimeOffset end, Func<T, bool> match) where T : HealthResult
    {
        if (Fail is { } fail)
            throw fail;
        lock (gate)
            return Task.FromResult<IList<T>>(samples.OfType<T>().Where(s => s.Start >= start && s.End <= end && match(s)).ToList());
    }
}
