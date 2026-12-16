// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using System.Runtime.InteropServices;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Diagnostics.OpenTelemetry.Tracing;
using Microsoft.Extensions.Logging;
using MongoDB.Driver.Core.Configuration;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Events;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Records driver command and pool measurements and warns about slow commands across the kernel's MongoDB clients.
/// </summary>
internal sealed class MongoDBCommandTelemetry
{
    /// <summary>Command completion histogram name.</summary>
    internal const string CommandDuration = "cratis.chronicle.mongodb.command.duration";

    /// <summary>Command failure counter name.</summary>
    internal const string CommandFailures = "cratis.chronicle.mongodb.command.failures";

    /// <summary>Tracked command gauge name.</summary>
    internal const string TrackedCommands = "cratis.chronicle.mongodb.command.in_flight";

    /// <summary>Oldest tracked command age gauge name.</summary>
    internal const string OldestCommandAge = "cratis.chronicle.mongodb.command.oldest_in_flight_age";

    /// <summary>Tracker overflow counter name.</summary>
    internal const string TrackingOverflow = "cratis.chronicle.mongodb.command.tracking_overflow";

    /// <summary>Pool checkout wait histogram name.</summary>
    internal const string PoolWait = "cratis.chronicle.mongodb.pool.checkout_duration";

    /// <summary>Pool checkout failure counter name.</summary>
    internal const string PoolFailures = "cratis.chronicle.mongodb.pool.checkout_failures";

    /// <summary>Gauge for retained kernel storage clients.</summary>
    internal const string RetainedClients = "cratis.chronicle.mongodb.client.retained";

    /// <summary>Bounded authentication mode tag.</summary>
    internal const string AuthenticationTag = "cratis.chronicle.mongodb.client.authentication";

    /// <summary>Bounded command name tag.</summary>
    internal const string CommandTag = "cratis.chronicle.mongodb.command.name";

    /// <summary>Bounded collection classification tag.</summary>
    internal const string CollectionTag = "cratis.chronicle.mongodb.collection.class";

    /// <summary>Bounded pool checkout failure reason tag.</summary>
    internal const string ReasonTag = "cratis.chronicle.mongodb.pool.checkout_failure_reason";

    const int MaximumTrackedCommands = 4096;
    const string Unknown = "unknown";

    readonly Meter _meter;
    readonly TimeProvider _time;
    readonly int _capacity;
    readonly Lock _gate = new();
    readonly Dictionary<(ConnectionId Connection, int Request), TrackedCommand> _pending = [];
    readonly ILogger? _logger;
    readonly TimeSpan _slowCommandThreshold;
    readonly TimeSpan _slowCommandLogInterval;
    readonly Lock _slowGate = new();
    readonly Dictionary<(string Command, string Collection), SlowWindow> _slowWindows = [];
    readonly ITimer? _report;
    readonly Histogram<double> _duration;
    readonly Counter<long> _failures;
    readonly Counter<long> _overflow;
    readonly Histogram<double> _poolWait;
    readonly Counter<long> _poolFailures;

    /// <summary>Initializes a subscriber on a kernel meter.</summary>
    /// <param name="meter">The meter that publishes the instruments.</param>
    /// <param name="time">The monotonic time provider for tracking command age and scheduling reports.</param>
    /// <param name="logger">The logger for slow-command warnings, if enabled.</param>
    /// <param name="slowCommandThreshold">The duration or age at which a command is slow. Zero or below disables logging.</param>
    /// <param name="slowCommandLogInterval">The throttle window and in-flight report period. Defaults to one minute.</param>
    /// <param name="capacity">Maximum simultaneously tracked commands.</param>
    internal MongoDBCommandTelemetry(
        Meter meter,
        TimeProvider time,
        ILogger? logger = null,
        TimeSpan slowCommandThreshold = default,
        TimeSpan? slowCommandLogInterval = null,
        int capacity = MaximumTrackedCommands)
    {
        _meter = meter;
        _time = time;
        _capacity = capacity;
        _logger = logger;
        _slowCommandThreshold = slowCommandThreshold;
        _slowCommandLogInterval = slowCommandLogInterval ?? TimeSpan.FromMinutes(1);
        _duration = meter.CreateHistogram<double>(CommandDuration, "ms", "Time to driver command completion");
        _failures = meter.CreateCounter<long>(CommandFailures, "{command}", "Commands the driver reported as failed");
        _overflow = meter.CreateCounter<long>(TrackingOverflow, "{command}", "Command starts not tracked because the tracker was full");
        _poolWait = meter.CreateHistogram<double>(PoolWait, "ms", "Time to check out a connection from the pool");
        _poolFailures = meter.CreateCounter<long>(PoolFailures, "{checkout}", "Failed connection pool checkouts");
        meter.CreateObservableGauge(TrackedCommands, ObserveTrackedCount, "{command}", "Tracked in-flight commands (a lower bound when saturated)");
        meter.CreateObservableGauge(OldestCommandAge, ObserveOldestAge, "ms", "Age of the oldest tracked in-flight command");

        if (_logger is not null && _slowCommandThreshold > TimeSpan.Zero)
        {
            _report = DetachedExecution.Start(() => time.CreateTimer(
                static state => ((MongoDBCommandTelemetry)state!).ReportOldestSlowCommand(),
                this,
                _slowCommandLogInterval,
                _slowCommandLogInterval));
        }
    }

    /// <summary>Publishes the retained client count by authentication mode.</summary>
    /// <param name="observe">The callback that measures the current counts.</param>
    internal void ObserveRetainedClients(Func<IEnumerable<Measurement<long>>> observe) =>
        _meter.CreateObservableGauge(RetainedClients, observe, "{client}", "Retained kernel storage clients by authentication mode");

    /// <summary>Attaches the subscriber to a driver cluster.</summary>
    /// <param name="builder">The cluster builder.</param>
    internal void Subscribe(ClusterBuilder builder) => builder
        .Subscribe<ClusterOpeningEvent>(MongoDBCollectionClassification.TrackCluster)
        .Subscribe<CommandStartedEvent>(Started)
        .Subscribe<CommandSucceededEvent>(Succeeded)
        .Subscribe<CommandFailedEvent>(Failed)
        .Subscribe<ConnectionPoolCheckedOutConnectionEvent>(checkedOut => _poolWait.Record(checkedOut.Duration.TotalMilliseconds))
        .Subscribe<ConnectionPoolCheckingOutConnectionFailedEvent>(CheckoutFailed);

    /// <summary>Tracks the driver command start if space is available.</summary>
    /// <param name="started">The driver event.</param>
    internal void Started(CommandStartedEvent started)
    {
        var command = ClassifyCommand(started.CommandName);
        var collection = MongoDBCollectionClassification.Classify(started, command);
        var pending = new TrackedCommand(
            _time.GetTimestamp(), command, collection, started.DatabaseNamespace?.DatabaseName ?? Unknown, CallingGrain.Current);
        lock (_gate)
        {
            if (_pending.Count < _capacity)
            {
                _pending.TryAdd((started.ConnectionId, started.RequestId), pending);
                return;
            }
        }

        _overflow.Add(1);
    }

    /// <summary>Records driver command success.</summary>
    /// <param name="succeeded">The driver event.</param>
    internal void Succeeded(CommandSucceededEvent succeeded) => Completed(
        (succeeded.ConnectionId, succeeded.RequestId), succeeded.CommandName, succeeded.Duration, false);

    /// <summary>Records driver command failure.</summary>
    /// <param name="failed">The driver event.</param>
    internal void Failed(CommandFailedEvent failed) => Completed(
        (failed.ConnectionId, failed.RequestId), failed.CommandName, failed.Duration, true);

    /// <summary>Reports the oldest tracked command if it has reached the slow-command threshold.</summary>
    internal void ReportOldestSlowCommand()
    {
        if (_report is null || _logger is null)
        {
            return;
        }

        var (oldest, age, overThreshold) = MeasureSlowCommands();
        if (oldest is { } command)
        {
            _logger.SlowCommandInFlight(command.Command, command.Collection, command.Database, age.TotalMilliseconds, command.GrainType, overThreshold);
        }
    }

    static string ClassifyCommand(string name) => name switch
    {
        "find" or "getMore" or "insert" or "update" or "delete" or "findAndModify" or
            "aggregate" or "count" or "distinct" or "createIndexes" => name,
        _ => MongoDBCollectionClassification.Other
    };

    (TrackedCommand? Oldest, TimeSpan Age, int OverThreshold) MeasureSlowCommands()
    {
        TrackedCommand? oldest = null;
        var overThreshold = 0;
        TimeSpan oldestAge = default;
        lock (_gate)
        {
            var now = _time.GetTimestamp();
            foreach (var pending in _pending.Values)
            {
                var age = _time.GetElapsedTime(pending.Timestamp, now);
                if (age < _slowCommandThreshold)
                {
                    continue;
                }

                overThreshold++;
                if (oldest is null || pending.Timestamp < oldest.Value.Timestamp)
                {
                    oldest = pending;
                    oldestAge = age;
                }
            }
        }

        return (oldest, oldestAge, overThreshold);
    }

    void Completed((ConnectionId Connection, int Request) key, string commandName, TimeSpan duration, bool failed)
    {
        var command = ClassifyCommand(commandName);
        TrackedCommand pending;
        lock (_gate)
        {
            if (!_pending.Remove(key, out pending))
            {
                pending = new(0, command, MongoDBCollectionClassification.Other, Unknown, Unknown);
            }
        }

        KeyValuePair<string, object?> commandTag = new(CommandTag, command);
        KeyValuePair<string, object?> collectionTag = new(CollectionTag, pending.Collection);
        _duration.Record(duration.TotalMilliseconds, commandTag, collectionTag);
        if (failed)
        {
            _failures.Add(1, commandTag, collectionTag);
        }

        if (duration >= _slowCommandThreshold)
        {
            LogSlowCompletion(pending, duration, failed);
        }
    }

    void LogSlowCompletion(TrackedCommand pending, TimeSpan duration, bool failed)
    {
        if (_report is null || _logger is null)
        {
            return;
        }

        var key = (pending.Command, pending.Collection);
        int suppressed;
        lock (_slowGate)
        {
            var now = _time.GetTimestamp();
            if (_slowWindows.TryGetValue(key, out var window) && _time.GetElapsedTime(window.Start, now) < _slowCommandLogInterval)
            {
                _slowWindows[key] = window with { Suppressed = window.Suppressed + 1 };
                return;
            }

            suppressed = window.Suppressed;
            _slowWindows[key] = new(now, 0);
        }

        _logger.SlowCommandCompleted(pending.Command, pending.Collection, pending.Database, duration.TotalMilliseconds, failed ? "failed" : "succeeded", pending.GrainType, suppressed);
    }

    void CheckoutFailed(ConnectionPoolCheckingOutConnectionFailedEvent failed)
    {
        var reason = failed.Reason switch
        {
            ConnectionCheckOutFailedReason.PoolClosed => "pool-closed",
            ConnectionCheckOutFailedReason.Timeout => "timeout",
            ConnectionCheckOutFailedReason.ConnectionError => "connection-error",
            _ => "other"
        };
        _poolFailures.Add(1, new KeyValuePair<string, object?>(ReasonTag, reason));
    }

    int ObserveTrackedCount()
    {
        lock (_gate)
        {
            return _pending.Count;
        }
    }

    double ObserveOldestAge()
    {
        lock (_gate)
        {
            var oldest = long.MaxValue;
            foreach (var pending in _pending.Values)
            {
                oldest = Math.Min(oldest, pending.Timestamp);
            }

            return oldest == long.MaxValue ? 0 : _time.GetElapsedTime(oldest).TotalMilliseconds;
        }
    }

    readonly record struct TrackedCommand(long Timestamp, string Command, string Collection, string Database, string GrainType);

    [StructLayout(LayoutKind.Auto)]
    readonly record struct SlowWindow(long Start, int Suppressed);
}
