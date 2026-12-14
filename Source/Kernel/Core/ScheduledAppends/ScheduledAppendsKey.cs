// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.ScheduledAppends;

namespace Cratis.Chronicle.ScheduledAppends;

/// <summary>
/// Identifies the grain that delivers the scheduled appends of one namespace.
/// </summary>
/// <param name="EventStore">The event store.</param>
/// <param name="Namespace">The namespace.</param>
internal record ScheduledAppendsKey(string EventStore, string Namespace)
{
    /// <summary>
    /// Resolves the grain of a namespace.
    /// </summary>
    /// <param name="factory">The grain factory.</param>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The namespace.</param>
    /// <returns>The grain.</returns>
    internal static IScheduledAppends Resolve(IGrainFactory factory, EventStoreName eventStore, EventStoreNamespaceName @namespace) =>
        factory.GetGrain<IScheduledAppends>(JsonSerializer.Serialize(new ScheduledAppendsKey(eventStore.Value, @namespace.Value)));

    /// <summary>
    /// Gets the storage of the namespace.
    /// </summary>
    /// <param name="storage">The kernel storage.</param>
    /// <returns>The scheduled append storage.</returns>
    internal IScheduledAppendsStorage Storage(IStorage storage) =>
        storage.GetEventStore(new EventStoreName(EventStore)).GetNamespace(new EventStoreNamespaceName(Namespace)).ScheduledAppends;
}
