// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;
using JobError = Cratis.Choreography.Storage.Jobs.JobError;

namespace Cratis.Chronicle.Observation.for_Observer.given;

public class an_observer_with_a_stored_catch_up_hold : an_observer_with_subscription_for_specific_event_type
{
    protected const ulong HeldEpoch = 7;
    protected static readonly Key _partition = "held-partition";
    protected static readonly EventSequenceNumber _jobPosition = 20UL;
    protected static readonly EventSequenceNumber _grantPosition = 30UL;
    protected static readonly EventSequenceNumber _seededPosition = 101UL;

    protected async Task RestoreStoredHold(EventSequenceNumber? claimPosition, Key? storedJobPartition = null, JobId? claimedJob = null)
    {
        _stateStorage.State = _stateStorage.State with
        {
            RunningState = ObserverRunningState.Disconnected,
            LastHandledEventSequenceNumber = 100UL,
            NextEventSequenceNumber = _seededPosition,
            CatchingUpPartitions = new HashSet<Key> { _partition },
            PartitionClaims = claimPosition is null
                ? null
                : [new(_partition, ClaimHolderKind.PartitionCatchUp, claimedJob, new(HeldEpoch), claimPosition, [])],
            OwnershipRevision = claimPosition is null ? null : new(HeldEpoch)
        };

        _jobStorage.GetJob(Arg.Any<JobId>()).Returns(Catch<JobState, JobError>.FromError(JobError.NotFound));
        if (storedJobPartition is not null)
        {
            var job = new JobState
            {
                Id = JobId.New(),
                Type = typeof(CatchUpObserverPartition),
                Status = JobStatus.Failed,
                Request = new CatchUpObserverPartitionRequest(_observerKey, _definitionStorage.State.Type, storedJobPartition, _jobPosition, [event_type])
                {
                    OwnershipEpoch = HeldEpoch
                }
            };
            _jobStorage.GetJob(job.Id).Returns(Catch<JobState, JobError>.Success(job));
            _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(call =>
            {
                var query = call.Arg<JobQuery>();
                var matches = (query.Type is null || query.Type == job.Type) &&
                    (query.Statuses.Count == 0 || query.Statuses.Contains(job.Status));
                return Catch<IImmutableList<JobState>>.Success(matches ? ImmutableList.Create(job) : ImmutableList<JobState>.Empty);
            });
        }

        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)100UL);
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(
            Arg.Is<EventSequenceNumber>(_ => _ <= _jobPosition), Arg.Any<IEnumerable<EventType>>(), (EventSourceId)_partition)
            .Returns(_jobPosition);
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(
            Arg.Is<EventSequenceNumber>(_ => _ > _jobPosition && _ <= _grantPosition), Arg.Any<IEnumerable<EventType>>(), (EventSourceId)_partition)
            .Returns(_grantPosition);
        _jobsManager.Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>())
            .Returns(Result<JobId, StartJobError>.Success(JobId.New()));

        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>())
            .Returns(EventSequenceNumber.Unavailable);
        await Crash();
        _observer.SetSubscription(subscription);
    }

    protected async Task RouteAndSettle()
    {
        await _observer.TransitionTo<Routing>();
        await _silo.TimerRegistry.FireAllAsync();
    }
}
