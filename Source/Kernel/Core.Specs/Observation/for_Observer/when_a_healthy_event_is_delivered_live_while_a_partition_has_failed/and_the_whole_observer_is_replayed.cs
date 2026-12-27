// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_healthy_event_is_delivered_live_while_a_partition_has_failed;

/// <summary>
/// The whole observer is replayed while the partition has failed with event 2 held back.
/// </summary>
public class and_the_whole_observer_is_replayed : given.a_held_back_event_above_the_failed_position
{
    async Task Because()
    {
        await _observer.Replay();
        await _observer.Replayed(3UL);
    }

    [Fact] void should_replay_the_observer() => _jobsManager.Received(1).Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>());
    [Fact] void should_continue_after_the_replayed_events() => _stateStorage.State.NextEventSequenceNumber.Value.ShouldEqual(4UL);
}
