// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_registering.and_a_deferred_change_adds_event_types;

/// <summary>
/// The durable subscription of a dormant observer was made with the previous definition, so it cannot hold the
/// subscription the registration owes (Cratis/Chronicle#6374).
/// </summary>
public class and_the_observer_is_dormant : given.a_change_adding_event_types_left_for_the_background_repair
{
    protected override IDormantObservers? CreateDormantObservers()
    {
        var dormant = Substitute.For<IDormantObservers>();
        dormant.Find(Arg.Any<ObserverKey>()).Returns(Task.FromResult<ObserverDurableSubscription?>(
            new ObserverDurableSubscription(ObserverSubscriptionKind.Projection, false, null, [])));
        return dormant;
    }

    async Task Because()
    {
        await _grain.Register([_incoming]);
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_subscribe_with_the_added_event_types_in_the_background_repair() => _subscribedEventTypes.Ids.ShouldContainOnly(_currentEventTypes.Select(_ => _.Id));
}
