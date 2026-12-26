// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using Cratis.Monads;
using JobError = Cratis.Choreography.Storage.Jobs.JobError;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_queued_partition_replay;

public class a_partition_with_replay_requests : given.an_observer_replaying_a_partition_from_a_held_back_event
{
    protected readonly List<(ReplayObserverPartitionRequest Request, JobId Id)> _starts = [];

    protected bool _loseStartAnswer;
    protected Func<ReplayObserverPartitionRequest, JobId, StartJobError?>? _startError;

    void Establish() => _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>())
        .Returns(call =>
        {
            var request = call.Arg<ReplayObserverPartitionRequest>();
            var id = JobId.New();
            _starts.Add((request, id));
            if (_loseStartAnswer) return Task.FromException<Result<JobId, StartJobError>>(new TimeoutException());
            return Task.FromResult(_startError?.Invoke(request, id) is { } error
                ? Result<JobId, StartJobError>.Failed(error)
                : Result<JobId, StartJobError>.Success(id));
        });

    protected async Task ReturnToRouting()
    {
        _observer.SetSubscription(subscription);
        await _observer.TransitionTo<Routing>();
    }

    protected async Task Complete(int start, bool handledAll = true)
    {
        var (request, id) = _starts[start];
        _jobStorage.GetJob(id).Returns(Catch<JobState, JobError>.Success(new JobState { Id = id, Request = request }));
        _jobStorage.Read<JobStateWithLastHandledEvent>(id).Returns(Catch<JobStateWithLastHandledEvent, JobError>.Success(new JobStateWithLastHandledEvent
        {
            Id = id,
            Request = request,
            HandledAllEvents = handledAll,
            AllReadEventsAcknowledged = handledAll
        }));
        await _observer.PartitionReplayed(_partition, EventSequenceNumber.First,
            handledAll ? EventSequenceNumber.First : EventSequenceNumber.Unavailable, [], request.OwnershipEpoch, id);
    }
}
