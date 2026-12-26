// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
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
    /// Finds the name an event store is registered under.
    /// </summary>
    /// <param name="storage">The storage holding the registered event stores.</param>
    /// <param name="eventStore">The event store to look for.</param>
    /// <returns>The name itself when registered, otherwise the only one registered in another casing, or null.</returns>
    internal static async Task<EventStoreName?> FindRegistered(this IStorage storage, EventStoreName eventStore)
    {
        var matches = (await storage.GetEventStores()).Where(name => CaseInsensitiveEventStoreNameComparer.Instance.Equals(name, eventStore)).ToArray();
        if (matches.Contains(eventStore)) return eventStore;
        return matches.Length == 1 ? matches[0] : null;
    }
}
