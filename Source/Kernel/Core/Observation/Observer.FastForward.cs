// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Alerts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    bool _isFastForwarding;

    /// <inheritdoc/>
    /// <remarks>
    /// Skips everything between where the observer is and the tail of the event sequence without invoking its
    /// subscriber. Catch-up and retry jobs for the observer are dropped, since the events they would handle are being
    /// skipped, and failed partitions are discarded for the same reason. Events appended after the tail was read are
    /// delivered as normal once the observer is routed again.
    /// </remarks>
    public async Task<FastForwardResult> FastForward()
    {
        ThrowIfSealed();
        await ThrowIfKeyDoesNotOwnDefinition();
        var previous = State.NextEventSequenceNumber;
        if (GetUnavailableOutcome() is { } unavailable)
        {
            return new(unavailable, previous, previous);
        }

        if (_liveHandOversInFlight > 0)
        {
            throw new InvalidOperationException($"Cannot fast forward observer '{_observerKey}': a catch-up job start is in flight, so its holds are kept. Retry once it has been listed.");
        }

        using var scope = logger.BeginObserverScope(_observerId, _observerKey);

        // From here to the committed state write, no catch-up, repair or retry may start: a call interleaving with an
        // await below (CaughtUp is AlwaysInterleave) would otherwise start a job bounded by the old tail while the hold
        // is released, and an event appended afterwards would be delivered both live and by that job.
        _isFastForwarding = true;
        EventSequenceNumber next;
        try
        {
            var tail = await _eventSequence.GetTailSequenceNumber();
            if (IsAlreadyAtTail(previous, tail))
            {
                return new(FastForwardOutcome.AlreadyAtTail, previous, previous);
            }

            next = tail.Next();
            await DropJobsSkippedByFastForward();
            if (Failures.HasFailedPartitions)
            {
                await DiscardFailedPartitions(AlertClearedReason.Cleared);
            }

            ApplyFastForwardState(next, tail);
            await WriteStateAsync();
        }
        finally
        {
            _isFastForwarding = false;
        }

        if (!IsQuarantined)
        {
            await TransitionTo<Routing>();
        }

        return new(FastForwardOutcome.FastForwarded, previous, next);
    }

    FastForwardOutcome? GetUnavailableOutcome()
    {
        if (IsRetired || _removed)
        {
            return FastForwardOutcome.NotAvailable;
        }

        if (State.RunningState == ObserverRunningState.Replaying || State.IsReplaying)
        {
            return FastForwardOutcome.Replaying;
        }

        return null;
    }

    bool IsAlreadyAtTail(EventSequenceNumber previous, EventSequenceNumber tail)
    {
        if (!tail.IsActualValue)
        {
            return true;
        }

        var hasPendingWork = IsWalkingEveryPartition || State.CatchingUpPartitions.Count != 0 || Failures.HasFailedPartitions ||
            _catchUpSkipRound?.Skips.Count > 0 || _catchUpSkipRanges.Any(_ => _.Value && _heldBackDeliveries[_.Key].First <= tail);
        return previous.IsActualValue && previous > tail && !hasPendingWork;
    }

    void ApplyFastForwardState(EventSequenceNumber next, EventSequenceNumber tail)
    {
        ClearCatchUpSkips();
        foreach (var (partition, onlySkip) in _catchUpSkipRanges.ToArray())
        {
            if (onlySkip) CompleteHeldBackDelivery(partition, tail);
        }

        State.CatchingUpPartitions.Clear();
        _ownerlessCatchUps.Clear();
        _partitionHoldsVersion++;
        _registeredCatchUpJob = JobId.NotSet;
        _catchUpWalkConcluded = true;
        _isPreparingCatchup = false;
        State = State with
        {
            NextEventSequenceNumber = next,
            TailEventSequenceNumber = tail
        };
    }

    async Task DropJobsSkippedByFastForward()
    {
        var skipped = await GetOutstandingJobsSkippedByFastForward();
        var stops = await Task.WhenAll(skipped.Select(async job => (job.Id, Result: await _jobsManager.Stop(job.Id))));
        var unstoppable = stops
            .Where(_ => _.Result.TryGetError(out var error) && error == StopJobError.CouldNotPersistStop)
            .Select(_ => _.Id)
            .ToArray();
        if (unstoppable.Length != 0)
        {
            throw new InvalidOperationException($"Cannot fast forward observer '{_observerKey}': catch-up job(s) {string.Join(", ", unstoppable)} could not be stopped, so their holds are kept.");
        }

        foreach (var job in skipped)
        {
            await _jobsManager.Delete(job.Id);
        }

        // The holds may only be released once no such job owns work any more. A removing job still drains, and
        // a successor started in the meantime is caught as well, since this matches on the request, not the id.
        var remaining = await GetOutstandingJobsSkippedByFastForward();
        if (remaining.Length != 0)
        {
            throw new InvalidOperationException($"Cannot fast forward observer '{_observerKey}': catch-up job(s) {string.Join(", ", remaining.Select(_ => _.Id))} are still draining, so their holds are kept. Retry once they are gone.");
        }
    }

    async Task<JobState[]> GetOutstandingJobsSkippedByFastForward()
    {
        var lookup = await storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace).Jobs.GetOutstandingJobs();
        if (!lookup.TryGetResult(out var jobs))
        {
            // A failed lookup is not proof that nothing is running, so the holds stay.
            throw new InvalidOperationException($"Cannot fast forward observer '{_observerKey}': the outstanding jobs could not be read, so the catch-up holds are kept.");
        }

        return [.. jobs.Where(job => job is { Request: IObserverJobRequest request } &&
                                   request is not ReplayObserverRequest &&
                                   request.ObserverKey == _observerKey)];
    }
}
