// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.Reducers;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_routing_with_an_ownerless_reducer_replay_and_the_definitions_can_not_be_read : given.an_observer_with_an_ownerless_partition_replay
{
    void Establish() => _eventStoreStorage.Reducers.GetAll().Returns(_ => Task.FromException<IEnumerable<ReducerDefinition>>(new InvalidOperationException("Unreadable")));

    Task Because() => RouteAndRepair();

    [Fact] void should_treat_the_read_model_as_shared() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
    [Fact] void should_not_fail_the_partition() => Failed.ShouldBeEmpty();
}
