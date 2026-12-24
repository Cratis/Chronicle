// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_catch_up_is_claimed_while_routing_leaves_observing.given;

/// <summary>
/// A state hook returns the snapshot it was handed. A claim granted while it waits is written, but the snapshot replaces the
/// observer's state before the grant reads back what it wrote, so the job was started without its claim (Cratis/Chronicle#7007).
/// </summary>
public class a_catch_up_claimed_during_a_transition : for_Observer.given.an_observer_with_controlled_persistence
{
    protected readonly for_Observer.given.grain_turns _turns = new();
    protected ulong? _epochHandedToJob;
    protected ulong? _persistedEpoch;
    protected bool _leavingWasHeld;
    protected bool _grantWasBeingWritten;
    protected bool _routingWasHeld;
    protected bool _jobRegistered;

    readonly TaskCompletionSource _lookup = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _unsubscribe = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _write = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _tail = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly List<(JobId Job, ulong? Epoch)> _started = [];

    async Task Establish()
    {
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>()).Returns(call =>
        {
            var job = JobId.New();
            _started.Add((job, call.Arg<CatchUpObserverRequest>().OwnershipEpoch));
            return Result<JobId, StartJobError>.Success(job);
        });
        await _observer.CatchUp();
        await _observer.RegisterCatchingUpPartitions(_started[0].Job, _started[0].Epoch, []);

        _jobsManager.GetJobs(Arg.Any<JobQuery>()).Returns(async _ =>
        {
            await _lookup.Task;
            return (IImmutableList<JobState>)ImmutableList<JobState>.Empty;
        });
        _appendedEventsQueues.Unsubscribe(Arg.Any<AppendedEventsQueueSubscription>()).Returns(_ =>
        {
            _leavingWasHeld = true;
            return _unsubscribe.Task;
        });
        _eventSequence.GetTailSequenceNumber().Returns(async _ =>
        {
            // Admitting a catch-up reads the tail as well. Only routing reads it once the hook that leaves observing is released.
            if (!_unsubscribe.Task.IsCompleted) return EventSequenceNumber.Unavailable;
            _routingWasHeld = true;
            await _tail.Task;
            return EventSequenceNumber.Unavailable;
        });
    }

    /// <summary>
    /// Claims a catch-up while the hook that leaves observing waits, and registers the job it started.
    /// </summary>
    /// <param name="handleMeanwhile">What the observer handles while the hook waits.</param>
    protected void ClaimWhileLeavingObserving(Action handleMeanwhile)
    {
        var spill = _turns.Call(_observer.CatchUp);
        _turns.RunUntilIdle();
        var conclusion = _turns.Call(() => _observer.CaughtUp(_started[0].Job, EventSequenceNumber.Unavailable, EventSequenceNumber.Unavailable));
        _turns.RunUntilIdle();
        handleMeanwhile();

        _writes.BeforeWrite = () =>
        {
            _grantWasBeingWritten = true;
            return _write.Task;
        };
        _lookup.SetResult();
        _turns.RunUntilIdle();

        _unsubscribe.SetResult();
        _turns.RunUntilIdle();

        _writes.BeforeWrite = () => Task.CompletedTask;
        _write.SetResult();
        _turns.Complete(spill);
        _persistedEpoch = _writes.PersistedState.ObserverWideClaim?.Epoch.Value;

        var (job, epoch) = _started[^1];
        _epochHandedToJob = epoch;
        _turns.Complete(_turns.Call(async () => _jobRegistered = await _observer.RegisterCatchingUpPartitions(job, epoch, [(Key)"partition"])));

        _tail.SetResult();
        _turns.Complete(conclusion);
    }
}
