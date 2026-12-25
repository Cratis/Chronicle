// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer.when_routing_an_ownerless_catch_up_hold;

public class and_a_replay_was_asked_for_before_it_is_settled : given.an_observer_with_a_stored_catch_up_hold
{
    async Task Establish()
    {
        await RestoreStoredHold(null);
        await _observer.TransitionTo<Routing>();
        await _observer.ReplayPartition(_partition);
    }

    async Task Because() => await _silo.TimerRegistry.FireAllAsync();

    [Fact] void should_start_the_replay() => _jobsManager.Received(1).Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(
        Arg.Is<ReplayObserverPartitionRequest>(_ => _.Key == _partition && _.ReplaysAllEventTypes));
}
