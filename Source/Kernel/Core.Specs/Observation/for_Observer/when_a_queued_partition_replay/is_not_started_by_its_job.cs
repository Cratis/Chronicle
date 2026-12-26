// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_queued_partition_replay;

[PerFactSpecificationLifecycle]
public class is_not_started_by_its_job : a_partition_with_replay_requests
{
    [Theory]
    [InlineData(StartJobError.NotAdmitted, false)]
    [InlineData(StartJobError.CouldNotPrepareJobSteps, false)]
    [InlineData(StartJobError.CouldNotPrepareJobSteps, true)]
    public async Task should_keep_the_request_and_attempt_one_start_per_watchdog_tick(StartJobError error, bool hasStoredJob)
    {
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>(), (EventSourceId)_partition)
            .Returns(EventSequenceNumber.Unavailable);
        await _observer.ReplayPartitionTo(_partition, EventSequenceNumber.First);
        await _observer.ReplayPartition(_partition);
        _startError = (request, job) =>
        {
            if (hasStoredJob)
            {
                HasOutstandingJobs(new JobState
                {
                    Id = job,
                    Status = JobStatus.Failed,
                    Request = request,
                    StatusChanges = [new() { Status = JobStatus.PreparingSteps }, new() { Status = JobStatus.Failed }]
                });
            }

            return error;
        };

        await Complete(0);

        _stateStorage.State.PartitionRepairs!.Single().Partition.ShouldEqual(_partition);
        _stateStorage.State.RunningState.ShouldEqual(ObserverRunningState.Active);
        _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
        _starts.Count.ShouldEqual(2);
        await _observer.Handle(_partition, [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, _heldBack)]);
        _starts.Count.ShouldEqual(2);
        await _subscriber.DidNotReceive().OnNext(_partition, Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());

        await _observer.RunWatchdogAsync();
        _starts.Count.ShouldEqual(3);
        _stateStorage.State.PartitionRepairs!.Single().Partition.ShouldEqual(_partition);

        _startError = null;
        await _observer.RunWatchdogAsync();
        _starts.Count.ShouldEqual(4);
        await Complete(3);
        _stateStorage.State.PartitionRepairs.ShouldBeNull();
    }
}
