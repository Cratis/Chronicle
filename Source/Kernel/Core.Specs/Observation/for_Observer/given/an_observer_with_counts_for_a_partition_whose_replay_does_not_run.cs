// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.given;

public class an_observer_with_counts_for_a_partition_whose_replay_does_not_run : an_observer_replaying_a_partition_from_a_held_back_event
{
    protected static readonly EventType _replayed = new("replayed", EventTypeGeneration.First);
    protected static readonly EventTypeId _other = "other";
    protected Dictionary<EventTypeId, EventCount> _stored;
    static readonly JobId _fullReplayJob = JobId.New();

    protected EventCount Total => _stateStorage.State.HandledEventCount;

    void Establish()
    {
        _stored = new() { [_replayed.Id] = 2UL, [_other] = 3UL };
        _stateStorage.State = _stateStorage.State with
        {
            HandledEventCount = 15UL,
            HandledEventCountPerEventType = new Dictionary<EventTypeId, EventCount> { [_replayed.Id] = 5UL, [_other] = 10UL }
        };
        _observerHandledCountsStorage.GetFor(_observerId, _partition).Returns(_ => new Dictionary<EventTypeId, EventCount>(_stored));
        _observerHandledCountsStorage.RemoveFor(_observerId, _partition).Returns(_ =>
        {
            _stored.Clear();
            return Task.CompletedTask;
        });
        _observerHandledCountsStorage.RemoveAllFor(_observerId).Returns(_ =>
        {
            _stored.Clear();
            return Task.CompletedTask;
        });
        _observerHandledCountsStorage.Increment(_observerId, _partition, Arg.Any<IReadOnlyDictionary<EventTypeId, EventCount>>()).Returns(call =>
        {
            Store(call.Arg<IReadOnlyDictionary<EventTypeId, EventCount>>());
            return Task.CompletedTask;
        });
        _observerHandledCountsStorage.Increment(_observerId, Arg.Any<IReadOnlyCollection<KeyValuePair<Key, IReadOnlyDictionary<EventTypeId, EventCount>>>>()).Returns(call =>
        {
            foreach (var (_, counts) in call.Arg<IReadOnlyCollection<KeyValuePair<Key, IReadOnlyDictionary<EventTypeId, EventCount>>>>()) Store(counts);
            return Task.CompletedTask;
        });
        ReplayJobStartFails(StartJobError.NotAdmitted);
    }

    protected void ReplayJobStarts(JobId jobId) => _jobsManager
        .Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>())
        .Returns(Task.FromResult(Cratis.Monads.Result<JobId, StartJobError>.Success(jobId)));

    protected void FullReplayJobStarts() => _jobsManager
        .Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
        .Returns(Task.FromResult(Cratis.Monads.Result<JobId, StartJobError>.Success(_fullReplayJob)));

    protected void FullReplayJobIsRunning() => HasOutstandingJobs(new JobState
    {
        Id = _fullReplayJob,
        Status = JobStatus.Running,
        Request = new ReplayObserverRequest(_observerKey, ObserverType.Reactor, [])
    });

    void Store(IReadOnlyDictionary<EventTypeId, EventCount> counts)
    {
        foreach (var (eventType, count) in counts)
        {
            _stored[eventType] = _stored.GetValueOrDefault(eventType, EventCount.Zero) + count.Value;
        }
    }
}
