// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Namespaces;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Resolves subscriptions' outbox observers without creating namespaces missing on the source.
/// </summary>
/// <param name="grains">The grain factory.</param>
/// <param name="target">The target event store.</param>
internal sealed class EventStoreSubscriptionObservers(IGrainFactory grains, EventStoreName target)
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
        var canonical = await Task.WhenAll(namespaces.Select(name => GetSourceNamespace(definition, name)));
        return canonical.OfType<EventStoreNamespaceName>().Distinct().ToArray();
    }

    /// <summary>
    /// Finds the canonical source name for one eligible target namespace.
    /// </summary>
    /// <param name="definition">The subscription policy.</param>
    /// <param name="namespace">The target namespace.</param>
    /// <returns>The source namespace, if present.</returns>
    internal async Task<EventStoreNamespaceName?> GetSourceNamespace(EventStoreSubscriptionDefinition definition, EventStoreNamespaceName @namespace) =>
        SubscriptionObservation.Observes(@namespace) ? await grains.GetGrain<INamespaces>(definition.SourceEventStore).GetCanonical(@namespace) : null;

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
