// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_routing_with_an_ownerless_replay_of_a_reducer_in_a_rehearsal : given.an_observer_with_an_ownerless_partition_replay
{
    protected override ObserverKey _observerKey => new(_observerId, EventStoreName.NotSet, BranchScope.ForRehearsal(EventStoreNamespaceName.Default, "what-if").ScopedNamespace, EventSequenceId.Log);

    Task Because() => RouteAndRepair();

    [Fact] void should_no_longer_be_replaying_the_partition() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
    [Fact] void should_not_fail_the_partition() => Failed.ShouldBeEmpty();
}
