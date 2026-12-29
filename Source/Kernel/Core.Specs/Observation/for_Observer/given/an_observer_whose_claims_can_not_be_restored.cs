// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.given;

public class an_observer_whose_claims_can_not_be_restored : an_observer_with_subscription_for_specific_event_type
{
    protected static readonly Key _held = "held-partition";
    protected static readonly Key _registered = "wide-registration";
    protected readonly JobId _job = JobId.New();

    async Task Establish()
    {
        _stateStorage.State = _stateStorage.State with
        {
            RunningState = ObserverRunningState.Disconnected,
            LastHandledEventSequenceNumber = 100UL,
            NextEventSequenceNumber = 101UL,
            CatchingUpPartitions = new HashSet<Key> { _held },

            // A claim without a partition can not be restored, and takes the readable one with it.
            PartitionClaims =
            [
                new(_held, ClaimHolderKind.PartitionCatchUp, null, new(6UL), 30UL, []),
                new(null!, ClaimHolderKind.PartitionCatchUp, null, new(7UL), 30UL, [])
            ],
            OwnershipRevision = new(7UL)
        };
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)100UL);
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>())
            .Returns(EventSequenceNumber.Unavailable);
        HasOutstandingJobs(new JobState
        {
            Id = JobId.New(),
            Status = JobStatus.Running,
            Type = typeof(CatchUpObserverPartition),
            Request = new CatchUpObserverPartitionRequest(_observerKey, ObserverType.Reactor, _held, 20UL, [event_type])
        });
        await Crash();
        _observer.SetSubscription(subscription);
    }
}
