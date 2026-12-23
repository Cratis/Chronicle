// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation.Reducers;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_routing_with_an_ownerless_reducer_replay_of_a_shared_read_model : given.an_observer_with_an_ownerless_partition_replay
{
    void Establish() => _eventStoreStorage.Reducers.GetAll().Returns(Task.FromResult<IEnumerable<ReducerDefinition>>(
        [new ReducerDefinition("another-reducer", EventSequenceId.Log, [], _readModel, true, [])]));

    Task Because() => RouteAndRepair();

    [Fact] void should_no_longer_be_replaying_the_partition() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
    [Fact] void should_not_fail_the_partition() => Failed.ShouldBeEmpty();
}
