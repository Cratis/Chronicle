// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_matching_events_were_appended_during_the_job : given.an_observer_concluding_catch_up_behind_the_tail
{
    void Establish() => _log.AddRange([EventAt(11, "first"), EventAt(12, "second")]);

    async Task Because()
    {
        await Conclude();
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_deliver_the_new_events_in_order() => _delivered.ShouldEqual(_log);
    [Fact] void should_move_the_durable_cursor_past_the_gap() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)13UL);
    [Fact] void should_remain_observing() => _stateStorage.State.RunningState.ShouldEqual(ObserverRunningState.Active);
    [Fact] void should_not_start_another_job() => _jobsManager.DidNotReceive().Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>());
}
