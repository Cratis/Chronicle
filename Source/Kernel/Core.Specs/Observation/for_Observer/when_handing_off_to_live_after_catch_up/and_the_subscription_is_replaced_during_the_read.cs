// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_the_subscription_is_replaced_during_the_read : given.an_observer_concluding_catch_up_behind_the_tail
{
    async Task Establish()
    {
        _log.Add(EventAt(11));
        var subscription = await _observer.GetSubscription();
        _read = (from, through) =>
        {
            _observer.SetSubscription(subscription with { Filters = new(["different"]) });
            return ReadFromLog(from, through);
        };
    }

    async Task Because()
    {
        await Conclude();
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_not_deliver_events_selected_for_the_replaced_subscription() => _delivered.ShouldBeEmpty();
    [Fact] void should_not_advance_past_undelivered_events() => _stateStorage.State.NextEventSequenceNumber.Value.ShouldEqual(11UL);
}
