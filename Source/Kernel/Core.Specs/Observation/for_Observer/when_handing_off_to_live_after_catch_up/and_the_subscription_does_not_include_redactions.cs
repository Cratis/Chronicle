// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_the_subscription_does_not_include_redactions : given.an_observer_concluding_catch_up_behind_the_tail
{
    AppendedEvent[] _queueDelivery;

    async Task Establish()
    {
        _log.AddRange([RedactionAt(11), EventAt(12)]);
        var subscription = await _observer.GetSubscription();
        var queueSubscription = new AppendedEventsQueueObserverSubscription(_observerKey, EventTypeSet.From(_definitionStorage.State.EventTypes), subscription.Filters);
        _queueDelivery = [.. AppendedEventsQueue.SelectForSubscription(_log, queueSubscription)];
    }

    async Task Because()
    {
        await Conclude();
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_deliver_only_the_normal_event() => _delivered.ShouldEqual([_log[1]]);
    [Fact] void should_deliver_the_same_events_as_the_queue() => _delivered.ShouldEqual(_queueDelivery);
}
