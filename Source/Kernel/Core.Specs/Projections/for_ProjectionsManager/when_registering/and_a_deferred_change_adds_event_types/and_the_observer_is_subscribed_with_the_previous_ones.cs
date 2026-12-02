// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_registering.and_a_deferred_change_adds_event_types;

/// <summary>
/// The subscription an observer has from the previous definition is established, and events of the added types
/// were never delivered while it was taken for the one the registration owed (Cratis/Chronicle#6374).
/// </summary>
public class and_the_observer_is_subscribed_with_the_previous_ones : given.a_change_adding_event_types_left_for_the_background_repair
{
    EventTypeSet _subscribedWhenRegistrationReturned;

    async Task Because()
    {
        await _grain.Register([_incoming]);
        _subscribedWhenRegistrationReturned = _subscribedEventTypes;
        await _silo.TimerRegistry.FireAllAsync();
        await _grain.Register([_incoming]);
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_not_have_subscribed_during_the_registration() => _subscribedWhenRegistrationReturned.Ids.ShouldContainOnly(_previousEventTypes.Select(_ => _.Id));
    [Fact] void should_subscribe_with_the_added_event_types_in_the_background_repair() => _subscribedEventTypes.Ids.ShouldContainOnly(_currentEventTypes.Select(_ => _.Id));
    [Fact] void should_subscribe_only_once() => _subscribes.ShouldEqual(1);
    [Fact] void should_record_the_changed_definition() => _state.Projections.ShouldContainOnly(_incoming);
}
