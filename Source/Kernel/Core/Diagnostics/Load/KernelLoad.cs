// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Configuration;
using Cratis.DependencyInjection;
using Cratis.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Diagnostics.Load;

/// <summary>
/// Represents an implementation of <see cref="IKernelLoad"/>.
/// </summary>
/// <remarks>
/// <para>
/// It follows the grain calls of this silo from two sides: the calls the silo makes, from the moment they are sent to
/// the moment they are answered (running or queued at the grain, which is what a client's timeout is made of), and the
/// calls running on the silo's own grains, which for an interleaved grain is the number that grew to almost ten thousand
/// in the incident this was built for. Neither needs a grain: both are counted by the grain call filters in memory.
/// </para>
/// <para>
/// The status is derived from those numbers and the <see cref="Overload"/> limits. It turns degraded the moment a limit
/// is crossed and goes through recovering on the way back, so a silo that flaps around a limit does not flap its report.
/// </para>
/// <para>
/// The instruments are new and have no legacy name, so they are published under the convention names whatever
/// Telemetry:MetricNames selects. The attributes are the grain interface and, where the grain's key carries one, the
/// event store: never a grain key or an event source. Pending subscriber gauges take their event store from the caller.
/// </para>
/// </remarks>
[Singleton]
public sealed class KernelLoad : IKernelLoad, IPendingCallTracker
{
    static readonly TimeSpan _evaluationInterval = TimeSpan.FromSeconds(1);
    static readonly TimeSpan _oldestCallLogInterval = TimeSpan.FromMinutes(1);

    readonly ConcurrentDictionary<long, PendingEntry> _pending = new();
    readonly ConcurrentDictionary<Key, Counter> _running = new();
    readonly ConcurrentDictionary<Key, byte> _keys = new();
    readonly ConcurrentDictionary<Key, byte> _pendingGaugeKeys = new();
    readonly IOptions<ChronicleOptions> _options;
    readonly ILogger<KernelLoad> _logger;
    readonly TimeProvider _timeProvider;
    readonly object _evaluationLock = new();
    long _nextCall;
    int _openStreams;
    PendingCallSubject? _lastNamedSubject;
    long _lastNamedAt;
    bool _namedDuringDegradation;
    long _evaluatedAt;
    long _lastDegraded;
    volatile bool _hasEvaluated;
    KernelLoadStatus _status = KernelLoadStatus.Accepting;
    IReadOnlyList<string> _reasons = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="KernelLoad"/> class.
    /// </summary>
    /// <param name="options">The <see cref="IOptions{TOptions}"/> of <see cref="ChronicleOptions"/> holding the limits.</param>
    /// <param name="logger">The <see cref="ILogger{TCategoryName}"/> for logging.</param>
    /// <param name="meter">The <see cref="IMeter{T}"/> owning the instruments, if the host has one.</param>
    public KernelLoad(
        IOptions<ChronicleOptions> options,
        ILogger<KernelLoad> logger,
        [FromKeyedServices(WellKnown.MeterName)] IMeter<KernelLoad>? meter = null)
        : this(options, logger, meter?.ActualMeter, TimeProvider.System)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="KernelLoad"/> class.
    /// </summary>
    /// <param name="options">The <see cref="IOptions{TOptions}"/> of <see cref="ChronicleOptions"/> holding the limits.</param>
    /// <param name="logger">The <see cref="ILogger{TCategoryName}"/> for logging.</param>
    /// <param name="meter">The <see cref="Meter"/> owning the instruments, if any.</param>
    /// <param name="timeProvider">The <see cref="TimeProvider"/> to measure with.</param>
    internal KernelLoad(IOptions<ChronicleOptions> options, ILogger<KernelLoad> logger, Meter? meter, TimeProvider timeProvider)
    {
        _options = options;
        _logger = logger;
        _timeProvider = timeProvider;
        RegisterInstruments(meter);
    }

    /// <inheritdoc/>
    public KernelLoadStatus Status
    {
        get
        {
            Evaluate();
            return _status;
        }
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> Reasons
    {
        get
        {
            Evaluate();
            return _reasons;
        }
    }

    /// <inheritdoc/>
    public KernelLoadReport Report(int busiest = 20)
    {
        Evaluate();
        var grains = Snapshot().Select(_ => _.Load)
            .OrderByDescending(_ => _.OldestPendingAge)
            .ThenByDescending(_ => _.Pending)
            .ThenByDescending(_ => _.Running)
            .Take(busiest)
            .ToArray();
        return new KernelLoadReport(_status, _reasons, grains, Volatile.Read(ref _openStreams));
    }

    /// <inheritdoc/>
    public PendingCall BeginPending(string grainType, string eventStore) => BeginPending(grainType, eventStore, null);

    PendingCall IPendingCallTracker.BeginPending(string grainType, string eventStore, PendingCallSubject subject) =>
        BeginPending(grainType, eventStore, subject);

    /// <inheritdoc/>
    public void EndPending(PendingCall call) => _pending.TryRemove(call.Id, out _);

    /// <inheritdoc/>
    public void BeginRunning(string grainType, string eventStore)
    {
        var key = new Key(grainType, eventStore);
        _keys.TryAdd(key, 0);
        Interlocked.Increment(ref _running.GetOrAdd(key, static _ => new Counter()).Value);
    }

    /// <inheritdoc/>
    public void EndRunning(string grainType, string eventStore)
    {
        if (_running.TryGetValue(new Key(grainType, eventStore), out var counter))
        {
            Interlocked.Decrement(ref counter.Value);
        }
    }

    /// <inheritdoc/>
    public void StreamOpened() => Interlocked.Increment(ref _openStreams);

    /// <inheritdoc/>
    public void StreamClosed() => Interlocked.Decrement(ref _openStreams);

    static KeyValuePair<string, object?>[] TagsOf(GrainLoad load) => string.IsNullOrEmpty(load.EventStore)
        ? [new(WellKnownTelemetryAttributes.GrainType, load.GrainType)]
        : [new(WellKnownTelemetryAttributes.GrainType, load.GrainType), new(WellKnownTelemetryAttributes.EventStoreName, load.EventStore)];

    void RegisterInstruments(Meter? meter)
    {
        if (meter is null)
        {
            return;
        }

        meter.CreateObservableGauge(
            WellKnownMetricNames.GrainCallsRunning,
            () => Snapshot().Select(_ => new Measurement<int>(_.Load.Running, TagsOf(_.Load))).ToArray(),
            WellKnownMetricNames.GrainCallsRunningUnit,
            "Number of calls running on the grains of this silo, interleaved or not, per grain type and event store");
        meter.CreateObservableGauge(
            WellKnownMetricNames.GrainCallsPending,
            () => Snapshot(forPendingGauges: true).Select(_ => new Measurement<int>(_.Load.Pending, TagsOf(_.Load))).ToArray(),
            WellKnownMetricNames.GrainCallsPendingUnit,
            "Number of calls this silo has made to grains that have not been answered, per grain type and event store");
        meter.CreateObservableGauge(
            WellKnownMetricNames.GrainCallsOldestPendingAge,
            () => Snapshot(forPendingGauges: true).Select(_ => new Measurement<double>(_.Load.OldestPendingAge.TotalSeconds, TagsOf(_.Load))).ToArray(),
            WellKnownMetricNames.GrainCallsOldestPendingAgeUnit,
            "How long the oldest unanswered call this silo made to a grain has waited, per grain type and event store");
        meter.CreateObservableGauge(
            WellKnownMetricNames.KernelLoadStatus,
            () => (int)Status,
            WellKnownMetricNames.KernelLoadStatusUnit,
            "The load status of this silo: 0 accepting, 1 degraded, 2 recovering");
        meter.CreateObservableGauge(
            WellKnownMetricNames.GrpcStreamsOpen,
            () => Volatile.Read(ref _openStreams),
            WellKnownMetricNames.GrpcStreamsOpenUnit,
            "Number of gRPC streaming calls this silo is serving");
    }

    PendingCall BeginPending(string grainType, string eventStore, PendingCallSubject? subject)
    {
        var key = new Key(grainType, eventStore);
        _keys.TryAdd(key, 0);
        var id = Interlocked.Increment(ref _nextCall);
        var gaugeKey = subject is null ? key : new Key(grainType, subject.EventStore.Value);
        _pendingGaugeKeys.TryAdd(gaugeKey, 0);
        _pending[id] = new PendingEntry(key, gaugeKey, _timeProvider.GetTimestamp(), subject);
        return new PendingCall(id);
    }

    LoadSnapshot[] Snapshot(bool forPendingGauges = false)
    {
        var now = _timeProvider.GetTimestamp();
        var pending = FoldPending(forPendingGauges);
        var keys = forPendingGauges ? _pendingGaugeKeys.Keys.Union(_running.Keys) : _keys.Keys;
        var loads = new List<LoadSnapshot>();
        foreach (var key in keys)
        {
            var running = _running.TryGetValue(key, out var counter) ? Math.Max(Volatile.Read(ref counter.Value), 0) : 0;
            pending.TryGetValue(key, out var waiting);
            var age = waiting.Oldest is null ? TimeSpan.Zero : _timeProvider.GetElapsedTime(waiting.Oldest.Started, now);
            loads.Add(new(new GrainLoad(key.GrainType, key.EventStore, running, waiting.Count, age), waiting.Oldest?.Subject));
        }

        return [.. loads];
    }

    Dictionary<Key, (int Count, PendingEntry Oldest)> FoldPending(bool forPendingGauges)
    {
        var pending = new Dictionary<Key, (int Count, PendingEntry Oldest)>();
        foreach (var entry in _pending.Values)
        {
            var key = forPendingGauges ? entry.GaugeKey : entry.Key;
            pending.TryGetValue(key, out var current);
            pending[key] = (current.Count + 1, current.Oldest is null || entry.Started < current.Oldest.Started ? entry : current.Oldest);
        }

        return pending;
    }

    void Evaluate()
    {
        var overload = _options.Value.Overload;
        var now = _timeProvider.GetTimestamp();
        if (IsFresh(now))
        {
            return;
        }

        lock (_evaluationLock)
        {
            if (IsFresh(now))
            {
                return;
            }

            var oldest = default(LoadSnapshot);
            var reasons = overload.Enabled ? ReasonsFor(overload, out oldest) : [];
            var status = _status;
            if (reasons.Count > 0)
            {
                _lastDegraded = now;
                status = KernelLoadStatus.Degraded;
            }
            else if (status != KernelLoadStatus.Accepting)
            {
                status = _timeProvider.GetElapsedTime(_lastDegraded, now) < TimeSpan.FromSeconds(overload.RecoverySeconds)
                    ? KernelLoadStatus.Recovering
                    : KernelLoadStatus.Accepting;
            }

            var previous = _status;
            _status = status;
            _reasons = reasons;
            Volatile.Write(ref _evaluatedAt, now);
            _hasEvaluated = true;
            Announce(previous, status, reasons);
            AnnounceOldest(previous, oldest, now);
        }
    }

    bool IsFresh(long now) => _hasEvaluated && _timeProvider.GetElapsedTime(Volatile.Read(ref _evaluatedAt), now) < _evaluationInterval;

    List<string> ReasonsFor(Overload overload, out LoadSnapshot oldest)
    {
        oldest = default;
        var reasons = new List<string>();
        foreach (var snapshot in Snapshot())
        {
            var load = snapshot.Load;
            if (load.OldestPendingAge.TotalSeconds > overload.MaxOldestPendingCallAgeSeconds || load.Pending > overload.MaxPendingCalls)
            {
                reasons.Add($"{load.Pending} calls to {load.GrainType} are waiting for an answer (limit {overload.MaxPendingCalls}); the oldest has been waiting {load.OldestPendingAge.TotalSeconds:0} s (limit {overload.MaxOldestPendingCallAgeSeconds} s)");
                if (oldest.Load is null || load.OldestPendingAge > oldest.Load.OldestPendingAge)
                {
                    oldest = snapshot;
                }
            }

            if (load.Running > overload.MaxRunningCalls)
            {
                reasons.Add($"{load.Running} calls are running on {load.GrainType} (limit {overload.MaxRunningCalls})");
            }
        }

        return reasons;
    }

    void AnnounceOldest(KernelLoadStatus previous, LoadSnapshot oldest, long now)
    {
        if (previous != KernelLoadStatus.Degraded)
        {
            _namedDuringDegradation = false;
        }
        if (oldest.Subject is not { } subject || ShouldSuppressOldest(subject, now))
        {
            return;
        }

        _logger.OldestPendingCallNamed(subject.ObserverId, subject.ObserverType, subject.EventStore, subject.Namespace, oldest.Load.OldestPendingAge.TotalSeconds);
        _lastNamedSubject = subject;
        _lastNamedAt = now;
        _namedDuringDegradation = true;
    }

    bool ShouldSuppressOldest(PendingCallSubject subject, long now) =>
        _lastNamedSubject is { } last &&
        (_timeProvider.GetElapsedTime(_lastNamedAt, now) < _oldestCallLogInterval ||
         (_namedDuringDegradation && last.ObserverKey == subject.ObserverKey));

    void Announce(KernelLoadStatus previous, KernelLoadStatus current, List<string> reasons)
    {
        if (previous == current)
        {
            return;
        }

        if (current == KernelLoadStatus.Degraded)
        {
            _logger.KernelDegraded(string.Join("; ", reasons.Take(5)), reasons.Count);
        }
        else
        {
            _logger.KernelLoadStatusChanged(previous, current);
        }
    }

    readonly record struct Key(string GrainType, string EventStore);

    readonly record struct LoadSnapshot(GrainLoad Load, PendingCallSubject? Subject);

    sealed record PendingEntry(Key Key, Key GaugeKey, long Started, PendingCallSubject? Subject);

    sealed class Counter
    {
        public int Value;
    }
}
