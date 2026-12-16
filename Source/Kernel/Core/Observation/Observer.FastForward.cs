// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Alerts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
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

        using var scope = logger.BeginObserverScope(_observerId, _observerKey);

        var tail = await _eventSequence.GetTailSequenceNumber();
        if (IsAlreadyAtTail(previous, tail))
        {
            return new(FastForwardOutcome.AlreadyAtTail, previous, previous);
        }

        var next = tail.Next();
        await DropJobsSkippedByFastForward();
        if (Failures.HasFailedPartitions)
        {
            await DiscardFailedPartitions(AlertClearedReason.Cleared);
        }

        ApplyFastForwardState(next, tail);
        await WriteStateAsync();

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

        var hasPendingWork = State.CatchingUpPartitions.Count != 0 || Failures.HasFailedPartitions;
        return previous.IsActualValue && previous > tail && !hasPendingWork;
    }

    void ApplyFastForwardState(EventSequenceNumber next, EventSequenceNumber tail)
    {
        State.CatchingUpPartitions.Clear();
        _isPreparingCatchup = false;
        State = State with
        {
            NextEventSequenceNumber = next,
            TailEventSequenceNumber = tail
        };
    }

    async Task DropJobsSkippedByFastForward()
    {
        var jobs = await _jobsManager.GetUnfinishedJobs();
        var skipped = jobs
            .Where(job => job is { Request: IObserverJobRequest request } &&
                          request is not ReplayObserverRequest &&
                          request.ObserverKey == _observerKey)
            .ToArray();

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

        // The holds may only be released once the jobs are gone; a job that is still listed may still be delivering.
        var remaining = (await _jobsManager.GetUnfinishedJobs()).Select(_ => _.Id).Intersect(skipped.Select(_ => _.Id)).ToArray();
        if (remaining.Length != 0)
        {
            throw new InvalidOperationException($"Cannot fast forward observer '{_observerKey}': catch-up job(s) {string.Join(", ", remaining)} are still draining, so their holds are kept.");
        }
    }
}
