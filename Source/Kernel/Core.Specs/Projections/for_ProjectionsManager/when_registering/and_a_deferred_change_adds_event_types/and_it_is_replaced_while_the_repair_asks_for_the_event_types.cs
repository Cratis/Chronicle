// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_registering.and_a_deferred_change_adds_event_types;

/// <summary>
/// The repair of a deferred change has subscribed the observer and is asking it for its event types when the
/// definition is replaced again, by a registration that is deferred too. The answer must not settle what the
/// definition that replaced it owes: the observer has the event types of the replaced one.
/// </summary>
public class and_it_is_replaced_while_the_repair_asks_for_the_event_types : given.a_deferred_change_replaced_by_another_deferred_change
{
    readonly TaskCompletionSource<EventTypeSet> _eventTypesOfReplaced = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _askingReplaced = new(TaskCreationOptions.RunContinuationsAsynchronously);
    EventTypeSet _subscribedWhenReplaced;

    void Establish()
    {
        var asked = false;
        _observer.GetEventTypes().Returns(_ =>
        {
            if (asked) return Task.FromResult(_subscribedEventTypes);

            asked = true;
            _askingReplaced.TrySetResult();
            return _eventTypesOfReplaced.Task;
        });
    }

    async Task Because()
    {
        await _grain.Register([_incoming]);
        var repair = _silo.TimerRegistry.FireAllAsync();
        await _askingReplaced.Task;

        await RegisterTheLatestDeferred();
        _subscribedWhenReplaced = _subscribedEventTypes;

        _eventTypesOfReplaced.SetResult(_subscribedEventTypes);
        await repair;
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_have_the_event_types_of_the_replaced_definition_when_it_is_replaced() => _subscribedWhenReplaced.Ids.ShouldContainOnly(_currentEventTypes.Select(_ => _.Id));
    [Fact] void should_end_subscribed_with_the_event_types_of_the_latest_definition() => _subscribedEventTypes.Ids.ShouldContainOnly(_latestEventTypes.Select(_ => _.Id));
    [Fact] void should_subscribe_once_for_each_definition() => _subscribes.ShouldEqual(2);
    [Fact] void should_record_the_latest_definition() => _state.Projections.ShouldContainOnly(_latest);
}
