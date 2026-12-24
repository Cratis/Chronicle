// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_clearing_failed_partitions;

[PerFactSpecificationLifecycle]
public class and_an_interrupted_replay_belongs_to_a_reactor_that_can_not_be_replayed : given.an_observer_with_an_ownerless_partition_replay
{
    bool _wasFailed;

    protected override ObserverType TypeOfObserver => ObserverType.Reactor;

    protected override void BeforeActivation() => _definitionStorage.State = _definitionStorage.State with { IsReplayable = false };

    async Task Because()
    {
        await RouteAndRepair();
        _wasFailed = Failed.Any();
        await _observer.ClearFailedPartitions();
    }

    [Fact] void should_have_failed_the_partition() => _wasFailed.ShouldBeTrue();
    [Fact] void should_clear_the_failure() => Failed.ShouldBeEmpty();
    [Fact] void should_not_hold_the_partition() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
}
