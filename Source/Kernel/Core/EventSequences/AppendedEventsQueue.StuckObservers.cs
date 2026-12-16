// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Diagnostics.OpenTelemetry.Tracing;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.ObserverRouting;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.EventSequences;

/// <content>
/// The check for observers whose stored cursor has stopped advancing, with opt-in reconciliation for disconnected projections.
/// </content>
public partial class AppendedEventsQueue
{
    const int MaxStuckObserverReports = 20;

    readonly ObserverProgressWatch _progressWatch = new();
    DateTimeOffset? _lastProgressRead;

    static bool CanReportStuck(ObserverState state) =>
        state.AlertDisposition != AlertDisposition.Retired &&
        state.RunningState is not (ObserverRunningState.Quarantined or ObserverRunningState.Replaying) &&
        !state.IsReplaying && state.FailedPartitionCount == FailedPartitionCount.Zero;

    static async Task<ILookup<ObserverKey, string>?> ReadOutstandingObserverJobs(IJobStorage storage)
    {
        try
        {
            var result = await storage.GetOutstandingJobs();
            return result.TryGetResult(out var jobs)
                ? jobs.Where(job => job.Request is IObserverJobRequest)
                    .ToLookup(job => ((IObserverJobRequest)job.Request).ObserverKey, job => $"{job.Type}:{job.Status}")
                : null;
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            return null;
        }
    }

    static string DescribeJobs(IEnumerable<string> jobs) => jobs.Any() ? string.Join(", ", jobs) : "none";

    async Task TrackStuckObservers(ObserverRoutingTable table, DateTimeOffset now, ObserverBehindCheck.TailReads tails)
    {
        var after = _observers.StuckBehindAfter;
        if (after <= TimeSpan.Zero || ProgressReadIsCoolingDown(now, after))
        {
            return;
        }

        // Throttle attempts, not just successful reads. A failing store must not turn this into a per-pass scan.
        _lastProgressRead = now;
        try
        {
            var storage = _storage!.GetEventStore(_eventSequenceKey.EventStore).GetNamespace(_eventSequenceKey.Namespace);
            var states = (await storage.Observers.GetAll())
                .Where(state => state.Owner == _eventSequenceKey.EventSequenceId && IsServedHere(state.Identifier))
                .ToDictionary(state => state.Identifier);
            var cursors = states.ToDictionary(entry => entry.Key, entry => entry.Value.NextEventSequenceNumber);
            _progressWatch.Observe(cursors, now);

            var candidates = DueCandidates(table, now, after);
            var behind = await CheckStoredCursors(candidates, cursors, tails, now);
            var reports = behind.Where(key => CanReportStuck(states[key.ObserverId])).ToArray();
            if (reports.Length > 0)
            {
                await ReportStuckObservers(reports, states, table, now, storage.Jobs);
            }
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            Observe(() => _logger.StuckObserverCheckFailed(_eventSequenceKey, exception));
        }
    }

    bool ProgressReadIsCoolingDown(DateTimeOffset now, TimeSpan after) => _lastProgressRead is { } last && now - last < after;

    ObserverBehindCheckCandidate[] DueCandidates(ObserverRoutingTable table, DateTimeOffset now, TimeSpan after) =>
        _progressWatch.DueForCheck(now, after)
            .Select(id => table.TryGetRoute(id, out var route) ? route : null)
            .OfType<ObserverRoute>()
            .Where(route => route.EventSequenceId == _eventSequenceKey.EventSequenceId)
            .Select(route => new ObserverBehindCheckCandidate(KeyOf(route.ObserverId), route.EventTypes, route.AllEventTypes))
            .ToArray();

    async Task<IReadOnlyList<ObserverKey>> CheckStoredCursors(
        ObserverBehindCheckCandidate[] candidates,
        IReadOnlyDictionary<ObserverId, EventSequenceNumber> cursors,
        ObserverBehindCheck.TailReads tails,
        DateTimeOffset now)
    {
        if (candidates.Length == 0)
        {
            return [];
        }

        var comparison = await new ObserverBehindCheck(_storage!, _grainFactory).Check(_eventSequenceKey, candidates, cursors, tails);
        var notConfirmedUpToDate = comparison.ToWake.ToHashSet();
        foreach (var candidate in candidates.Where(candidate => !notConfirmedUpToDate.Contains(candidate.ObserverKey)))
        {
            _progressWatch.ConfirmedUpToDate(candidate.ObserverKey.ObserverId, now);
        }

        return comparison.Behind;
    }

    async Task ReportStuckObservers(
        ObserverKey[] reports,
        Dictionary<ObserverId, ObserverState> states,
        ObserverRoutingTable table,
        DateTimeOffset now,
        IJobStorage storage)
    {
        var jobs = await ReadOutstandingObserverJobs(storage);
        List<ObserverId>? missingProjections = _observers.RepairStuckProjectionSubscriptions ? [] : null;
        foreach (var key in reports.Take(MaxStuckObserverReports))
        {
            var liveSubscribed = ReportStuckObserver(key, states[key.ObserverId], now, jobs);
            if (missingProjections is not null && !liveSubscribed &&
                table.TryGetRoute(key.ObserverId, out var route) && route.Type == ObserverType.Projection)
            {
                missingProjections.Add(key.ObserverId);
            }
        }

        if (reports.Length > MaxStuckObserverReports)
        {
            Observe(() => _logger.StuckObserverReportsSuppressed(_eventSequenceKey, reports.Length - MaxStuckObserverReports));
        }

        if (missingProjections is { Count: > 0 })
        {
            var eventStore = _eventSequenceKey.EventStore;
            var @namespace = _eventSequenceKey.Namespace;
            var cooldown = _observers.StuckBehindAfter;

            // The manager reconciles disconnected observers; it does not rebuild a queue entry for an observer
            // that still reports an established subscription. A projection subscribing again can read the queue's
            // tail, so make the request off the queue turn, without its ambient context, and do not wait for it.
            _ = DetachedExecution.Start(() => _taskFactory.Run(() => RequestProjectionSubscriptionRepair(eventStore, @namespace, cooldown, missingProjections)));
        }
    }

    async Task RequestProjectionSubscriptionRepair(EventStoreName eventStore, EventStoreNamespaceName @namespace, TimeSpan cooldown, List<ObserverId> observerIds)
    {
        Observe(() => _logger.RequestingDisconnectedProjectionRepair(eventStore, @namespace, observerIds));
        try
        {
            await _grainFactory.GetGrain<IProjectionsManager>(eventStore).RepairSubscribedIn(@namespace, cooldown);
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            Observe(() => _logger.DisconnectedProjectionRepairRequestFailed(eventStore, @namespace, exception));
        }
    }

    bool ReportStuckObserver(ObserverKey key, ObserverState state, DateTimeOffset now, ILookup<ObserverKey, string>? jobs)
    {
        bool liveSubscribed;
        long wakes;
        lock (_subscriptionsLock)
        {
            liveSubscribed = _subscriptions.Exists(subscription => subscription.ObserverKey == key);
            wakes = _rings.GetValueOrDefault(key.ObserverId).Wakes;
        }

        var jobSummary = jobs is null ? "unknown" : DescribeJobs(jobs[key]);
        Observe(() => _logger.ObserverStuckBehind(
            key.ObserverId,
            key.EventStore,
            key.Namespace,
            key.EventSequenceId,
            state.NextEventSequenceNumber,
            _progressWatch.TimeUnchanged(key.ObserverId, now),
            state.RunningState,
            liveSubscribed,
            state.DurableSubscription is not null,
            state.CatchingUpPartitions.Count,
            wakes,
            jobSummary));
        Observe(() => _metrics?.ObserverStuckBehind(key.ObserverId));
        _progressWatch.Reported(key.ObserverId, now);
        return liveSubscribed;
    }
}
