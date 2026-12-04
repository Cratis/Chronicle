// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Diagnostics.Metrics;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Diagnostics;
using Cratis.DependencyInjection;
using Cratis.Metrics;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps;

/// <summary>Records silo-local projection futures activity and last-observed pending state.</summary>
/// <param name="meter">The Chronicle kernel meter.</param>
/// <param name="timeProvider">The clock used to sample pending age.</param>
[Singleton]
public sealed class ProjectionFuturesMetrics([FromKeyedServices(WellKnown.MeterName)] IMeter<ProjectionFuturesMetrics> meter, TimeProvider? timeProvider = null)
{
    const string ProjectionTag = "cratis.chronicle.projection.id";
    const string OutcomeTag = "cratis.chronicle.projection.futures.outcome";
    const string AttemptTag = "cratis.chronicle.projection.futures.attempt";

    readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    readonly Counter<long>? _stored = meter.ActualMeter?.CreateCounter<long>(WellKnownMetricNames.ProjectionFuturesStored, WellKnownMetricNames.ProjectionFuturesStoredUnit, "Projection futures added to storage");
    readonly Counter<long>? _resolved = meter.ActualMeter?.CreateCounter<long>(WellKnownMetricNames.ProjectionFuturesResolved, WellKnownMetricNames.ProjectionFuturesResolvedUnit, "Resolved projection futures removed from storage");
    readonly Counter<long>? _storageRetries = meter.ActualMeter?.CreateCounter<long>(WellKnownMetricNames.ProjectionFuturesStorageRetries, WellKnownMetricNames.ProjectionFuturesStorageRetriesUnit, "Projection future key retries against storage");
    readonly Counter<long>? _listReads = meter.ActualMeter?.CreateCounter<long>(WellKnownMetricNames.ProjectionFuturesListReads, WellKnownMetricNames.ProjectionFuturesListReadsUnit, "Reads of stored projection futures");
    readonly Counter<long>? _entriesReturned = meter.ActualMeter?.CreateCounter<long>(WellKnownMetricNames.ProjectionFuturesEntriesReturned, WellKnownMetricNames.ProjectionFuturesEntriesReturnedUnit, "Projection future entries returned by list reads");
    readonly Counter<long>? _rejectedCandidates = meter.ActualMeter?.CreateCounter<long>(WellKnownMetricNames.ProjectionFuturesRejectedCreationCandidates, WellKnownMetricNames.ProjectionFuturesRejectedCreationCandidatesUnit, "Later creation-event candidates rejected during parent key resolution");
    readonly Gauge<int>? _pending = meter.ActualMeter?.CreateGauge<int>(WellKnownMetricNames.ProjectionFuturesPending, WellKnownMetricNames.ProjectionFuturesPendingUnit, "Pending projection futures at last observation");
    readonly Gauge<double>? _oldestPendingAge = meter.ActualMeter?.CreateGauge<double>(WellKnownMetricNames.ProjectionFuturesOldestPendingAge, WellKnownMetricNames.ProjectionFuturesOldestPendingAgeUnit, "Age of the oldest pending projection future at last observation");

    /// <summary>Records a newly persisted future and samples the resulting pending state.</summary>
    /// <param name="key">The persisted futures store identity.</param>
    /// <param name="futures">The resulting pending futures.</param>
    internal void Stored(ProjectionFuturesKey key, IEnumerable<ProjectionFuture> futures)
    {
        Add(_stored, 1, Tags(key));
        ObservePending(key, futures, fromRead: false);
    }

    /// <summary>Records a removal and samples the resulting pending state.</summary>
    /// <param name="key">The persisted futures store identity.</param>
    /// <param name="futures">The resulting pending futures.</param>
    internal void Resolved(ProjectionFuturesKey key, IEnumerable<ProjectionFuture> futures)
    {
        Add(_resolved, 1, Tags(key));
        ObservePending(key, futures, fromRead: false);
    }

    /// <summary>Records the outcome of a stored key resolution retry.</summary>
    /// <param name="key">The persisted futures store identity.</param>
    /// <param name="outcome">The bounded retry outcome.</param>
    internal void Retried(ProjectionFuturesKey key, string outcome) =>
        Add(_storageRetries, 1, key, OutcomeTag, outcome);

    /// <summary>Records a read of persisted futures.</summary>
    /// <param name="key">The persisted futures store identity.</param>
    internal void ListRead(ProjectionFuturesKey key) => Add(_listReads, 1, Tags(key));

    /// <summary>Records rejection of a later creation-event candidate.</summary>
    /// <param name="key">The projection and namespace resolving the key.</param>
    /// <param name="attempt">The bounded resolution attempt kind.</param>
    internal void RejectedCandidate(ProjectionFuturesKey key, string attempt) =>
        Add(_rejectedCandidates, 1, key, AttemptTag, attempt);

    /// <summary>Samples the pending state and optionally records how many entries were read.</summary>
    /// <param name="key">The persisted futures store identity.</param>
    /// <param name="futures">The pending futures.</param>
    /// <param name="fromRead">Whether the sample came from a list read.</param>
    /// <param name="entriesReturned">The entries a list read transferred, when fewer than <paramref name="futures"/>.</param>
    internal void ObservePending(ProjectionFuturesKey key, IEnumerable<ProjectionFuture> futures, bool fromRead, int? entriesReturned = null)
    {
        if (!ShouldSample(fromRead))
        {
            return;
        }

        try
        {
            var (count, oldest) = PendingSample(futures);
            var tags = Tags(key);
            if (fromRead)
            {
                Add(_entriesReturned, entriesReturned ?? count, tags);
            }

            _pending?.Record(count, tags);
            var age = count == 0 ? 0 : Math.Max(0, (_time.GetUtcNow() - oldest).TotalSeconds);
            _oldestPendingAge?.Record(age, tags);
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            // Observing pending futures must not affect the projection or its stored state.
        }
    }

    static (int Count, DateTimeOffset Oldest) PendingSample(IEnumerable<ProjectionFuture> futures)
    {
        var count = 0;
        var oldest = DateTimeOffset.MaxValue;
        foreach (var future in futures)
        {
            ++count;
            if (future.Created < oldest)
            {
                oldest = future.Created;
            }
        }
        return (count, oldest);
    }

    static TagList Tags(ProjectionFuturesKey key) => new()
    {
        { WellKnownTelemetryAttributes.EventStoreName, key.EventStore.Value },
        { WellKnownTelemetryAttributes.EventStoreNamespace, key.Namespace.Value },
        { ProjectionTag, key.ProjectionId.Value }
    };

    static void Add(Counter<long>? counter, long value, TagList tags)
    {
        try
        {
            counter?.Add(value, tags);
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            // Metrics are observation only.
        }
    }

    static void Add(Counter<long>? counter, long value, ProjectionFuturesKey key, string tagName, string tagValue)
    {
        try
        {
            var tags = Tags(key);
            tags.Add(tagName, tagValue);
            counter?.Add(value, tags);
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            // Metrics are observation only.
        }
    }

    bool ShouldSample(bool fromRead) =>
        _pending?.Enabled is true || _oldestPendingAge?.Enabled is true || (fromRead && _entriesReturned?.Enabled is true);
}
