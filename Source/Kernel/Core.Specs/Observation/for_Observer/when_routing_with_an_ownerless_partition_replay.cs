// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_routing_with_an_ownerless_partition_replay : given.an_observer_with_subscription_for_specific_event_type
{
    static readonly Key _partition = "A";
    static readonly EventSequenceNumber _heldBack = 45UL;

    async Task Establish()
    {
        _stateStorage.State = _stateStorage.State with
        {
            LastHandledEventSequenceNumber = 50UL,
            NextEventSequenceNumber = 51UL,
            ReplayingPartitions = new HashSet<Key> { _partition },
            PartitionClaims = [new PartitionClaim(_partition, ClaimHolderKind.PartitionReplay, null, new(1UL), _heldBack, [])],
            OwnershipRevision = 1UL
        };
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)50UL);
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(_heldBack, Arg.Any<IEnumerable<EventType>>(), (EventSourceId)"A").Returns(_heldBack);

        // The claims ledger is restored on activation, so the persisted claim has to be in place before it.
        await Crash();
        _observer.SetSubscription(subscription);
    }

    Task Because() => _observer.TransitionTo<Routing>();

    [Fact] void should_catch_up_from_the_held_back_event() => _jobsManager.Received(1)
        .Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Is<CatchUpObserverPartitionRequest>(_ => _.Key == _partition && _.FromSequenceNumber == _heldBack));
    [Fact] void should_no_longer_be_replaying_the_partition() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
    [Fact] void should_not_move_the_cursor() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)51UL);
}
