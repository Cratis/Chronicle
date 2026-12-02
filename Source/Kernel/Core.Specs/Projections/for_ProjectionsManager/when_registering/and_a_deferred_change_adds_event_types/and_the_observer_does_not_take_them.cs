// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_registering.and_a_deferred_change_adds_event_types;

/// <summary>
/// The subscription is owed until the observer has the event types of the registered definition. An observer that
/// is established without them is subscribed again by the next repair instead of being taken for subscribed.
/// </summary>
public class and_the_observer_does_not_take_them : given.a_change_adding_event_types_left_for_the_background_repair
{
    int _subscribesAfterTheFirstRepair;

    protected override bool ObserverTakesEventTypes => false;

    async Task Because()
    {
        await _grain.Register([_incoming]);
        await _silo.TimerRegistry.FireAllAsync();
        _subscribesAfterTheFirstRepair = _subscribes;
        await _grain.Register([_incoming]);
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_subscribe_in_the_first_repair() => _subscribesAfterTheFirstRepair.ShouldEqual(1);
    [Fact] void should_subscribe_again_in_the_next_repair() => _subscribes.ShouldEqual(2);
}
