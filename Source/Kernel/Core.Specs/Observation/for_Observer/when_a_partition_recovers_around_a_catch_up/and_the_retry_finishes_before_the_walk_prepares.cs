// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.for_Observer.given;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

/// <summary>The observer-wide job chose its start while the partition was still failing.</summary>
[PerFactSpecificationLifecycle]
public class and_the_retry_finishes_before_the_walk_prepares : given.a_failing_partition_during_a_catch_up_walk
{
    /// <summary>The walk leaves out the events the retry has already read.</summary>
    [Fact]
    public void should_leave_the_recovered_partition_out_of_the_walk() => _skippedByWalk.ShouldContain((Key)Partition);

    /// <summary>Operator retry does not treat a key owed by catch-up as a new failure.</summary>
    /// <returns>Awaitable task.</returns>
    [Fact]
    public async Task should_not_start_another_retry_for_the_recovered_partition() =>
        (await _observer.TryStartRecoverJobForFailedPartition((Key)Partition)).ShouldEqual(PartitionRecoveryOutcome.PartitionNotFound);

    /// <summary>A replay taking ownership does not inherit a recovered exclusion from catch-up.</summary>
    /// <returns>Awaitable task.</returns>
    [Fact]
    public async Task should_not_exclude_the_recovered_partition_from_a_replay()
    {
        var replayId = JobId.New();
        IEnumerable<Key> excludedByReplay = [(Key)Partition];
        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>()).Returns(async _ =>
        {
            excludedByReplay = await _observer.GetFailedPartitionKeys();
            return Result<JobId, StartJobError>.Success(replayId);
        });

        (await _observer.Replay()).ShouldEqual(replayId);
        excludedByReplay.ShouldBeEmpty();
    }

    /// <summary>The walk passes later events; only those beyond the retry's reach need another read.</summary>
    /// <returns>Awaitable task.</returns>
    [Fact]
    public async Task should_catch_up_the_partition_once_from_after_the_retry()
    {
        Append(9UL, Partition);
        Append(11UL, Partition);
        Append(12UL, "other");
        await ConcludeWalk();

        var requests = _partitionCatchUps.Where(_ => _.Key == (Key)Partition).ToArray();
        requests.Select(_ => _.FromSequenceNumber).ShouldEqual(new EventSequenceNumber[] { 8UL });

        var request = requests.Single();
        var events = new an_in_memory_event_sequence();
        foreach (var appended in _log)
        {
            events.Append(appended.Context.SequenceNumber.Value, appended.Context.EventSourceId);
        }

        var step = new a_partition_step_run();
        await step.InitializeAsync();
        await step.Run(
            _observer,
            subscription,
            _pageSubscriber,
            events,
            new(request.ObserverKey, request.ObserverType, request.Key, request.FromSequenceNumber, EventSequenceNumber.Max, EventObservationState.None, request.EventTypes));
        _deliveredToPartition.ShouldEqual(new ulong[] { 9UL, 11UL });
    }

    async Task Establish()
    {
        await _observer.CatchUp();
        await RetrySucceeds();
        var (job, request) = _walks.Single();
        await _observer.RegisterCatchingUpPartitions(job, request.OwnershipEpoch, [], true, preparingSteps: true);
        _skippedByWalk = await _observer.GetFailedPartitionKeys();
    }
}
