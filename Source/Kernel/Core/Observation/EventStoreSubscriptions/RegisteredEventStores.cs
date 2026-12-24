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
    /// Storage resolves event store names without regard to casing, while <see cref="IStorage.HasEventStore"/> compares them exactly.
    /// </remarks>
    internal static async Task<bool> IsRegistered(this IStorage storage, EventStoreName eventStore) =>
        (await storage.GetEventStores()).Contains(eventStore, CaseInsensitiveEventStoreNameComparer.Instance);
}
