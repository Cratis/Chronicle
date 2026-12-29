// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Extension methods for asking which event stores are registered without registering any.
/// </summary>
internal static class RegisteredEventStores
{
    /// <summary>
    /// Checks whether an event store is registered, under its name in any casing.
    /// </summary>
    /// <param name="storage">The storage holding the registered event stores.</param>
    /// <param name="eventStore">The event store to look for.</param>
    /// <returns>Whether it is registered.</returns>
    /// <remarks>
    /// An event store registered under another casing is not missing, while <see cref="IStorage.HasEventStore"/> compares names exactly.
    /// This says only that the event store exists; grains and storage may still tell the two spellings apart.
    /// </remarks>
    internal static async Task<bool> IsRegistered(this IStorage storage, EventStoreName eventStore) =>
        (await storage.GetEventStores()).Contains(eventStore, CaseInsensitiveEventStoreNameComparer.Instance);

    /// <summary>
    /// Gets the name the source of a pinned subscription is registered under.
    /// </summary>
    /// <param name="storage">The storage holding the registered event stores.</param>
    /// <param name="subscription">The subscription being registered.</param>
    /// <param name="source">The source as the subscription names it.</param>
    /// <param name="pin">A generation the subscription pins.</param>
    /// <returns>The name itself when registered, otherwise the only one registered in another casing.</returns>
    /// <exception cref="EventTypeGenerationNotRegisteredForObserver">The source is not registered, so neither is the generation.</exception>
    /// <exception cref="EventStoreSubscriptionSourceNameIsAmbiguous">The source is registered only in other casings, and in more than one.</exception>
    internal static async Task<EventStoreName> GetRegisteredSource(this IStorage storage, EventStoreSubscriptionId subscription, EventStoreName source, EventType pin)
    {
        var matches = (await storage.GetEventStores()).Where(name => CaseInsensitiveEventStoreNameComparer.Instance.Equals(name, source)).Distinct().ToArray();
        if (matches.Contains(source)) return source;
        return matches switch
        {
            [] => throw new EventTypeGenerationNotRegisteredForObserver(pin),
            [var only] => only,
            _ => throw new EventStoreSubscriptionSourceNameIsAmbiguous(subscription, source)
        };
    }
}
