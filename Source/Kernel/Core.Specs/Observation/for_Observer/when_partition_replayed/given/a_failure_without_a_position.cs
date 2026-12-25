// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;
using JobError = Cratis.Choreography.Storage.Jobs.JobError;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed.given;

public class a_failure_without_a_position : an_observer_with_replaying_partition
{
    protected static readonly EventType _replayedType = new("d9a13e10-21a4-4cfc-896e-fda8dfeb79bb", EventTypeGeneration.First);
    protected JobStateWithLastHandledEvent _job;

    protected ReplayObserverPartitionRequest Request => (_job.Request as ReplayObserverPartitionRequest)!;
    protected bool PartitionIsFailed => _failedPartitionsStorage.State.IsFailed(_partition);

    void Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { EventTypes = [_replayedType] };
        _stateStorage.State = _stateStorage.State with { FailedPartitionCount = 1 };
        _failedPartitionsStorage.State.AddFailedPartition(_partition, EventSequenceNumber.Unavailable);
        _failedPartitionsStorage.State.Quarantine(_partition);
        EventSequenceDoesNotHaveNextEvent(_lastHandledEventSequenceNumber);

        _job = new JobStateWithLastHandledEvent
        {
            Id = JobId.New(),
            Type = typeof(ReplayObserverPartition),
            Status = JobStatus.Running,
            Created = DateTimeOffset.UtcNow.AddMinutes(1),
            HandledAllEvents = true,
            AllReadEventsAcknowledged = true,
            EventTypesRead = [_replayedType],
            FiltersApplied = new([], string.Empty, string.Empty),
            Progress = new() { TotalSteps = 1, SuccessfulSteps = 1 },
            Request = new ReplayObserverPartitionRequest(_observerKey, _definitionStorage.State.Type, _partition, EventSequenceNumber.First, EventSequenceNumber.Max, [_replayedType])
            {
                ReplaysAllEventTypes = true
            }
        };
        _jobStorage.Read<JobStateWithLastHandledEvent>(_job.Id).Returns(_ => Catch<JobStateWithLastHandledEvent, JobError>.Success(_job));
    }

    protected Task CompleteReplay() =>
        _observer.PartitionReplayed(_partition, _lastHandledEventSequenceNumber, _lastHandledEventSequenceNumber, [_replayedType], null, _job.Id);
}
