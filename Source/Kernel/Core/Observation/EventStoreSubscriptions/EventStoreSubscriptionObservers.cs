// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Resolves subscriptions' outbox observers without creating namespaces missing on the source.
/// </summary>
/// <param name="grains">The grain factory.</param>
/// <param name="storage">The storage holding the registered event stores.</param>
/// <param name="target">The target event store.</param>
internal sealed class EventStoreSubscriptionObservers(IGrainFactory grains, IStorage storage, EventStoreName target)
{
    /// <summary>
    /// Gets the current target namespaces.
    /// </summary>
    /// <returns>The namespace names.</returns>
    internal Task<IEnumerable<EventStoreNamespaceName>> TargetNamespaces() => grains.GetGrain<INamespaces>(target).GetAll();

    /// <summary>
    /// Resolves eligible target namespaces to distinct source namespaces.
    /// </summary>
    /// <param name="definition">The subscription policy.</param>
    /// <param name="namespaces">The target namespaces.</param>
    /// <returns>The namespaces that exist on the source.</returns>
    internal async Task<EventStoreNamespaceName[]> CanonicalNamespaces(EventStoreSubscriptionDefinition definition, IEnumerable<EventStoreNamespaceName> namespaces)
    {
        var eligible = namespaces.Where(SubscriptionObservation.Observes).ToArray();
        if (eligible.Length == 0 || !await SourceIsRegistered(definition)) return [];

        var canonical = await Task.WhenAll(eligible.Select(name => FindInRegisteredSource(definition, name)));
        return canonical.OfType<EventStoreNamespaceName>().Distinct().ToArray();
    }

    /// <summary>
    /// Finds the canonical source name for one eligible target namespace.
    /// </summary>
    /// <param name="definition">The subscription policy.</param>
    /// <param name="namespace">The target namespace.</param>
    /// <returns>The source namespace, if present.</returns>
    internal async Task<EventStoreNamespaceName?> GetSourceNamespace(EventStoreSubscriptionDefinition definition, EventStoreNamespaceName @namespace) =>
        SubscriptionObservation.Observes(@namespace) && await SourceIsRegistered(definition) ? await FindInRegisteredSource(definition, @namespace) : null;

    /// <summary>
    /// Checks whether the source event store has been registered.
    /// </summary>
    /// <param name="definition">The subscription policy.</param>
    /// <returns>Whether the source is registered.</returns>
    /// <remarks>
    /// Getting the storage or the namespaces of an event store registers it, so a source must be known to exist before either is asked for.
    /// </remarks>
    internal Task<bool> SourceIsRegistered(EventStoreSubscriptionDefinition definition) => storage.IsRegistered(definition.SourceEventStore);

    /// <summary>
    /// Finds the canonical name of a namespace in a source that is known to be registered.
    /// </summary>
    /// <param name="definition">The subscription policy.</param>
    /// <param name="namespace">The namespace to find.</param>
    /// <returns>The source namespace, if present.</returns>
    internal Task<EventStoreNamespaceName?> FindInRegisteredSource(EventStoreSubscriptionDefinition definition, EventStoreNamespaceName @namespace) =>
        grains.GetGrain<INamespaces>(definition.SourceEventStore).GetCanonical(@namespace);

    /// <summary>
    /// Resolves the source outbox observer for a subscription.
    /// </summary>
    /// <param name="definition">The subscription policy.</param>
    /// <param name="namespace">The canonical source namespace.</param>
    /// <returns>The source observer.</returns>
    internal IObserver For(EventStoreSubscriptionDefinition definition, EventStoreNamespaceName @namespace) =>
        grains.GetGrain<IObserver>(new ObserverKey(EventStoreSubscriptionObserverIds.For(definition.Identifier, target), definition.SourceEventStore, @namespace, EventSequenceId.Outbox));

    /// <summary>
    /// Checks whether the observer finished establishing the given policy.
    /// </summary>
    /// <param name="observer">The source observer.</param>
    /// <param name="definition">The subscription policy.</param>
    /// <returns>Whether the observer has established the policy.</returns>
    internal async Task<bool> IsEstablished(IObserver observer, EventStoreSubscriptionDefinition definition)
    {
        var current = await observer.GetSubscription();
        if (current is not { IsSubscribed: true } || current.GenerationDelivery != definition.GenerationDelivery ||
            current.SubscriberType != typeof(IEventStoreSubscriptionObserverSubscriber) || !Equals(current.Arguments, target.Value))
        {
            return false;
        }

        var typesMatch = definition.GenerationDelivery == EventGenerationDelivery.Pinned
            ? current.EventTypes.ToHashSet().SetEquals(definition.EventTypes)
            : current.EventTypes.Select(type => type.Id).ToHashSet().SetEquals(definition.EventTypes.Select(type => type.Id));
        return typesMatch && await observer.IsSubscriptionEstablished();
    }

    /// <summary>
    /// Checks all canonical source namespaces for the committed policy.
    /// </summary>
    /// <param name="definition">The committed policy.</param>
    /// <returns>Whether every relevant observer has established the policy.</returns>
    internal async Task<bool> AllEstablished(EventStoreSubscriptionDefinition definition)
    {
        var canonical = await CanonicalNamespaces(definition, await TargetNamespaces());
        var results = await Task.WhenAll(canonical.Select(ns => CheckEstablished(definition, ns)));
        return results.All(ready => ready);
    }

    async Task<bool> CheckEstablished(EventStoreSubscriptionDefinition definition, EventStoreNamespaceName @namespace)
    {
        try
        {
            return await IsEstablished(For(definition, @namespace), definition);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return false;
        }
    }
}
