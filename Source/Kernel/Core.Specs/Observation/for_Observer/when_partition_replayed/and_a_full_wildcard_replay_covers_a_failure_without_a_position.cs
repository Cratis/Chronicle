// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;
using JobError = Cratis.Choreography.Storage.Jobs.JobError;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed;

public class and_a_full_wildcard_replay_covers_a_failure_without_a_position : for_Observer.given.an_observer
{
    static readonly Key _partition = "some-partition";
    readonly JobId _job = JobId.New();
    ReplayObserverPartitionRequest _request;

    async Task Establish()
    {
        await _observer.SubscribeToAllEvents<NullObserverSubscriber>(ObserverType.Reactor, SiloAddress.Zero);
        _failedPartitionsStorage.State.AddFailedPartition(_partition, EventSequenceNumber.Unavailable);
        _failedPartitionsStorage.State.Quarantine(_partition);
        _stateStorage.State = _stateStorage.State with { FailedPartitionCount = 1 };
        EventSequenceDoesNotHaveNextEvent(42UL);

        var created = DateTimeOffset.UtcNow;
        _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Do<ReplayObserverPartitionRequest>(request => _request = request))
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(_job)));
        await _observer.ReplayPartition(_partition);
        var completed = new JobStateWithLastHandledEvent
        {
            Id = _job,
            Created = created,
            Status = JobStatus.Running,
            Request = _request,
            HandledAllEvents = true,
            AllReadEventsAcknowledged = true,
            EventTypesRead = (await _observer.GetEventTypes()).ToArray(),
            FiltersApplied = new([], string.Empty, string.Empty),
            Progress = new() { TotalSteps = 1, SuccessfulSteps = 1 }
        };
        _jobStorage.Read<JobStateWithLastHandledEvent>(_job).Returns(Catch<JobStateWithLastHandledEvent, JobError>.Success(completed));
    }

    Task Because() => _observer.PartitionReplayed(_partition, 42UL, 42UL, _request.EventTypes.ToArray(), _request.OwnershipEpoch, _job);

    [Fact] void should_report_no_explicit_event_types() => _request.EventTypes.ShouldBeEmpty();
    [Fact] void should_resolve_the_failure() => _failedPartitionsStorage.State.IsFailed(_partition).ShouldBeFalse();
    [Fact] void should_decrement_failed_partition_count() => _stateStorage.State.FailedPartitionCount.ShouldEqual(FailedPartitionCount.Zero);
}
