// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer.when_routing_an_ownerless_catch_up_hold;

public class with_only_a_seeded_claim : given.an_observer_with_a_stored_catch_up_hold
{
    Task Establish() => RestoreStoredHold(_seededPosition);

    Task Because() => _observer.TransitionTo<Routing>();

    [Fact] void should_record_failure_instead_of_catching_up_from_the_seeded_position()
    {
        _jobsManager.DidNotReceive().Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(
            Arg.Is<CatchUpObserverPartitionRequest>(_ => _.Key == _partition && _.FromSequenceNumber == _seededPosition));
        _failedPartitionsStorage.State.IsFailed(_partition).ShouldBeTrue();
    }
}
