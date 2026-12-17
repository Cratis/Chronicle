// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_a_redaction_of_a_subscribed_type_is_in_the_gap : given.an_observer_concluding_catch_up_behind_the_tail
{
    async Task Establish()
    {
        var subscription = await _observer.GetSubscription();
        var redaction = new EventType(GlobalEventTypes.Redaction, EventTypeGeneration.First);
        _definitionStorage.State = _definitionStorage.State with { EventTypes = [event_type, redaction] };
        _observer.SetSubscription(subscription with { EventTypes = EventTypeSet.From(_definitionStorage.State.EventTypes) });
        _log.Add(RedactionAt(11));
    }

    async Task Because()
    {
        await Conclude();
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_deliver_the_redaction_when_subscribed_to_it() => _delivered.ShouldEqual(_log);
}
