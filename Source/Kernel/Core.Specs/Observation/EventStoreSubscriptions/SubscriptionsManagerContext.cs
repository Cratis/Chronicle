// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Helpers for specifying the event store subscriptions manager.
/// </summary>
public static class SubscriptionsManagerContext
{
    /// <summary>
    /// The event stores the managers under specification subscribe to. A source must be registered to be observed.
    /// </summary>
    static readonly EventStoreName[] _sources = ["Source", "Admin", "FormerSource", "Lobby", "Other", "Studio", "StudioAdmin", "producer"];

    /// <summary>
    /// Adds storage in which the event stores used as sources are registered.
    /// </summary>
    /// <param name="silo">The <see cref="TestKitSilo"/>.</param>
    /// <returns>The <see cref="IStorage"/> that was added.</returns>
    public static IStorage AddEventStoreStorage(this TestKitSilo silo)
    {
        var storage = Substitute.For<IStorage>();
        storage.GetEventStores().Returns(_ => Task.FromResult<IEnumerable<EventStoreName>>(_sources));
        silo.AddService(storage);
        return storage;
    }

    internal static CommittedSubscriptionEvents AddCommittedSubscriptions(this TestKitSilo silo, IStorage storage, EventStoreName target)
    {
        var history = new CommittedSubscriptionEvents(storage.GetEventStore(target), target);
        silo.AddService(history.Serializer);
        return history;
    }

    internal static ObserverSubscription LiveSubscription(EventStoreName target, EventTypeSet types, EventGenerationDelivery mode = EventGenerationDelivery.Compatibility) =>
        ObserverSubscription.Unsubscribed with
        {
            ObserverId = new ObserverId("subscription"),
            EventTypes = types,
            GenerationDelivery = mode,
            SubscriberType = typeof(IEventStoreSubscriptionObserverSubscriber),
            Arguments = target.Value
        };

    /// <summary>
    /// Makes the namespaces of an event store answer that every namespace asked for exists, under the name it was asked for.
    /// </summary>
    /// <param name="namespaces">The <see cref="INamespaces"/> substitute.</param>
    /// <returns>The same <see cref="INamespaces"/>, for continuing.</returns>
    public static INamespaces HasEveryNamespace(this INamespaces namespaces)
    {
        namespaces.GetCanonical(Arg.Any<EventStoreNamespaceName>())
            .Returns(call => Task.FromResult<EventStoreNamespaceName?>(call.Arg<EventStoreNamespaceName>()));
        return namespaces;
    }
}
