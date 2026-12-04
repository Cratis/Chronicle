// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_registering.and_a_deferred_change_adds_event_types;

/// <summary>
/// The repair of a deferred change is subscribing the observer when the definition is replaced by a registration
/// that subscribes it right away. The subscribe of the replaced definition lands last and leaves the observer with
/// its event types. Nothing is owed for revival then, so the repair that follows reconciles the subscription: a
/// fresh one would take an observer quarantined meanwhile out of quarantine.
/// </summary>
public class and_it_is_replaced_while_the_repair_subscribes_the_observer : given.a_deferred_change_replaced_by_another_deferred_change
{
    readonly TaskCompletionSource _releaseReplaced = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _subscribingReplaced = new(TaskCreationOptions.RunContinuationsAsynchronously);
    int _freshSubscribes;
    int _reconciles;

    void Establish()
    {
        _observer
            .Subscribe<IProjectionObserverSubscriber>(default, default!, default!, default, default, default, default, default)
            .ReturnsForAnyArgs(async call =>
            {
                var eventTypes = call.ArgAt<EventTypeSet>(1);
                if (++_freshSubscribes == 1)
                {
                    _subscribingReplaced.TrySetResult();
                    await _releaseReplaced.Task;
                }

                _subscribedEventTypes = eventTypes;
            });
        _observer
            .ReconcileSubscription<IProjectionObserverSubscriber>(default, default!, default!, default, default, default, default, default)
            .ReturnsForAnyArgs(call =>
            {
                _reconciles++;
                _subscribedEventTypes = call.ArgAt<EventTypeSet>(1);
                return Task.CompletedTask;
            });
    }

    async Task Because()
    {
        await _grain.Register([_incoming]);
        var repair = _silo.TimerRegistry.FireAllAsync();
        await _subscribingReplaced.Task;

        await _grain.Register([_latest]);

        _releaseReplaced.SetResult();
        await repair;

        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_end_subscribed_with_the_event_types_of_the_latest_definition() => _subscribedEventTypes.Ids.ShouldContainOnly(_latestEventTypes.Select(_ => _.Id));
    [Fact] void should_reconcile_the_subscription_in_the_repair_that_follows() => _reconciles.ShouldEqual(1);
    [Fact] void should_subscribe_afresh_only_for_what_the_registrations_owed() => _freshSubscribes.ShouldEqual(2);
}
