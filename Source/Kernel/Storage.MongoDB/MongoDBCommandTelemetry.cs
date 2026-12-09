// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using MongoDB.Driver.Core.Configuration;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Events;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Records driver command and pool measurements across the kernel's MongoDB clients.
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

    readonly Meter _meter;
    readonly TimeProvider _time;
    readonly int _capacity;
    readonly Lock _gate = new();
    readonly Dictionary<(ConnectionId Connection, int Request), TrackedCommand> _pending = [];
    readonly Histogram<double> _duration;
    readonly Counter<long> _failures;
    readonly Counter<long> _overflow;
    readonly Histogram<double> _poolWait;
    readonly Counter<long> _poolFailures;

    /// <summary>Initializes a subscriber on a kernel meter.</summary>
    /// <param name="meter">The meter that publishes the instruments.</param>
    /// <param name="time">The monotonic time provider for tracking command age.</param>
    /// <param name="capacity">Maximum simultaneously tracked commands.</param>
    internal MongoDBCommandTelemetry(Meter meter, TimeProvider time, int capacity = MaximumTrackedCommands)
    {
        _meter = meter;
        _time = time;
        _capacity = capacity;
        _duration = meter.CreateHistogram<double>(CommandDuration, "ms", "Time to driver command completion");
        _failures = meter.CreateCounter<long>(CommandFailures, "{command}", "Commands the driver reported as failed");
        _overflow = meter.CreateCounter<long>(TrackingOverflow, "{command}", "Command starts not tracked because the tracker was full");
        _poolWait = meter.CreateHistogram<double>(PoolWait, "ms", "Time to check out a connection from the pool");
        _poolFailures = meter.CreateCounter<long>(PoolFailures, "{checkout}", "Failed connection pool checkouts");
        meter.CreateObservableGauge(TrackedCommands, ObserveTrackedCount, "{command}", "Tracked in-flight commands (a lower bound when saturated)");
        meter.CreateObservableGauge(OldestCommandAge, ObserveOldestAge, "ms", "Age of the oldest tracked in-flight command");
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
        .Subscribe<CommandFailedEvent>(failed => Completed((failed.ConnectionId, failed.RequestId), failed.CommandName, failed.Duration, true))
        .Subscribe<ConnectionPoolCheckedOutConnectionEvent>(checkedOut => _poolWait.Record(checkedOut.Duration.TotalMilliseconds))
        .Subscribe<ConnectionPoolCheckingOutConnectionFailedEvent>(CheckoutFailed);

    /// <summary>Tracks the driver command start if space is available.</summary>
    /// <param name="started">The driver event.</param>
    internal void Started(CommandStartedEvent started)
    {
        var command = ClassifyCommand(started.CommandName);
        var collection = MongoDBCollectionClassification.Classify(started, command);
        var pending = new TrackedCommand(_time.GetTimestamp(), collection);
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

    static string ClassifyCommand(string name) => name switch
    {
        "find" or "getMore" or "insert" or "update" or "delete" or "findAndModify" or
            "aggregate" or "count" or "distinct" or "createIndexes" => name,
        _ => MongoDBCollectionClassification.Other
    };

    void Completed((ConnectionId Connection, int Request) key, string commandName, TimeSpan duration, bool failed)
    {
        var command = ClassifyCommand(commandName);
        string collection;
        lock (_gate)
        {
            collection = _pending.Remove(key, out var pending)
                ? pending.Collection
                : MongoDBCollectionClassification.Other;
        }

        KeyValuePair<string, object?> commandTag = new(CommandTag, command);
        KeyValuePair<string, object?> collectionTag = new(CollectionTag, collection);
        _duration.Record(duration.TotalMilliseconds, commandTag, collectionTag);
        if (failed)
        {
            _failures.Add(1, commandTag, collectionTag);
        }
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

    readonly record struct TrackedCommand(long Timestamp, string Collection);
}
