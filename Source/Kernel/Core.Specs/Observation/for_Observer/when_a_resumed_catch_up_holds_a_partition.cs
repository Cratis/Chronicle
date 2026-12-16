// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer;

[PerFactSpecificationLifecycle]
public class when_a_resumed_catch_up_holds_a_partition : given.an_observer_with_subscription_for_specific_event_type
{
    const string Partition = "held-partition";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_hold_live_delivery_and_defer_replay_until_catch_up_concludes(bool walksAllPartitions)
    {
        var job = JobId.New();
        await _observer.RegisterCatchingUpPartitions(job, null, walksAllPartitions ? [] : [(Key)Partition], walksAllPartitions);
        await _observer.Handle(Partition, [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 1UL)]);
        await _observer.ReplayPartition(Partition);

        await _subscriber.DidNotReceive().OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());
        await _jobsManager.DidNotReceive().Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>());

        await _observer.CaughtUp(job, 1UL, 1UL);

        await _jobsManager.Received(1).Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(
            Arg.Is<ReplayObserverPartitionRequest>(request => request.Key == (Key)Partition));
    }

    [Fact]
    public async Task should_hold_new_partitions_when_adopting_a_running_walk()
    {
        var job = JobId.New();
        _jobsManager.GetJobs(Arg.Any<JobQuery>()).Returns(ImmutableList.Create(new JobState
        {
            Id = job,
            Status = JobStatus.Running,
            Request = new CatchUpObserverRequest(_observerKey, ObserverType.Reactor, EventSequenceNumber.First, [])
        }));
        _jobStepStorage.GetForJob(job, Arg.Any<JobStepStatus[]>()).Returns(
            Catch<IImmutableList<JobStepState>>.Success(ImmutableList.Create<JobStepState>(new HandleEventsForObserverState())));

        await _observer.CatchUp();
        await _observer.Handle(Partition, [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 1UL)]);

        (await _observer.IsPreparingCatchup()).ShouldBeFalse();
        await _subscriber.DidNotReceive().OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());
    }

    [Fact]
    public async Task should_catch_up_again_and_resume_live_delivery_when_the_walk_disappears()
    {
        var disappeared = JobId.New();
        var replacement = JobId.New();
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(Result<JobId, StartJobError>.Success(disappeared), Result<JobId, StartJobError>.Success(replacement));
        await _observer.CatchUp();
        var epoch = _stateStorage.State.ObserverWideClaim!.Epoch.Value;
        await _observer.RegisterCatchingUpPartitions(disappeared, epoch, [], walkingEveryPartition: true);
        _jobStorage.GetJob(disappeared).Returns(Cratis.Choreography.Storage.Jobs.JobError.NotFound);
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)1UL);
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>())
            .Returns((EventSequenceNumber)1UL);
        _jobsManager.ClearReceivedCalls();

        await _observer.RunWatchdogAsync();

        await _jobsManager.Received(1).Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>());
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>())
            .Returns(EventSequenceNumber.Unavailable);
        await _observer.CaughtUp(replacement, 1UL, 1UL);
        await _observer.Handle(Partition, [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 2UL)]);

        await _subscriber.Received(1).OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());
    }

    [Fact]
    public async Task should_not_start_failed_partition_recovery_while_held()
    {
        _failedPartitionsState.Partitions = [new() { Partition = (Key)Partition }];
        await _observer.RegisterCatchingUpPartitions(JobId.New(), null, [(Key)Partition]);

        await _observer.TryStartRecoverJobForFailedPartition(Partition);

        await _jobsManager.DidNotReceive().Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>());
    }
}
