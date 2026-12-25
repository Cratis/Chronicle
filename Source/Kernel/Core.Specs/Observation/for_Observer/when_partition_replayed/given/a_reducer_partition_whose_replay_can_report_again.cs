// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;
using JobError = Cratis.Choreography.Storage.Jobs.JobError;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed.given;

/// <summary>
/// A replay rebuilt the read model, but only the removal of its hold was stored: the failure is still there, and the job
/// reports once more when it is resumed.
/// </summary>
public class a_reducer_partition_whose_replay_can_report_again : a_partition_only_a_replay_recovers
{
    protected static readonly DateTimeOffset _failedAt = DateTimeOffset.UtcNow.AddMinutes(-10);
    protected ReplayObserverPartitionRequest _started;

    protected FailedPartition Failure => _failedPartitionsStorage.State.Partitions.Single(_ => _.Partition == _partition);
    protected int ReplayStartMarks => Failure.Attempts.Count(_ => _.Messages.SequenceEqual([Observer.ReplayStartedReason]));

    void Establish()
    {
        GivenObserver(ObserverType.Reducer, Observer.LostCatchUpReason);
        foreach (var attempt in Failure.Attempts)
        {
            attempt.Occurred = _failedAt;
        }

        _job.Created = _failedAt.AddMinutes(1);
        _job.ReadModelReplaced = true;
        _stateStorage.State = _stateStorage.State with { ReplayingPartitions = new HashSet<Key>() };
        EventSequenceDoesNotHaveNextEvent(_lastHandledEventSequenceNumber);
    }

    protected async Task<JobStateWithLastHandledEvent> StartLaterReplay(bool replacesReadModel, TimeSpan clockDifference = default)
    {
        var jobId = JobId.New();
        _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Do<ReplayObserverPartitionRequest>(OnStarting))
            .Returns(Result<JobId, StartJobError>.Success(jobId));
        await _observer.ReplayPartition(_partition);

        var job = new JobStateWithLastHandledEvent
        {
            Id = jobId,
            Type = _job.Type,
            Status = JobStatus.Running,
            Created = DateTimeOffset.UtcNow + clockDifference,
            HandledAllEvents = true,
            AllReadEventsAcknowledged = true,
            ReadModelReplaced = replacesReadModel,
            EventTypesRead = _job.EventTypesRead,
            FiltersApplied = _job.FiltersApplied,
            Progress = new() { TotalSteps = 1, SuccessfulSteps = 1 },
            Request = _started
        };
        _jobStorage.Read<JobStateWithLastHandledEvent>(jobId).Returns(_ => Catch<JobStateWithLastHandledEvent, JobError>.Success(job));
        return job;
    }

    protected virtual void OnStarting(ReplayObserverPartitionRequest request) => _started = request;

    protected Task Report(JobStateWithLastHandledEvent job) => _observer.PartitionReplayed(
        _partition,
        _lastHandledEventSequenceNumber,
        _lastHandledEventSequenceNumber,
        [_replayedType],
        ((ReplayObserverPartitionRequest)job.Request).OwnershipEpoch,
        job.Id);
}
