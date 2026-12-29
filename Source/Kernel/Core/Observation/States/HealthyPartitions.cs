// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Observation.States;

/// <summary>
/// Looks up whether partitions that have not failed have events, as those of failed partitions belong to their retry jobs.
/// </summary>
internal static class HealthyPartitions
{
    /// <summary>
    /// Finds out whether any partition that has not failed has events from a position on.
    /// </summary>
    /// <param name="from">The position to look from.</param>
    /// <param name="observer">The observer that knows its failed partitions.</param>
    /// <param name="storage">The storage holding the key index.</param>
    /// <param name="observerKey">The key of the observer.</param>
    /// <param name="readerScope">The event types to look for.</param>
    /// <param name="replayingPartitions">Partitions being replayed, whose events are left to the catch-up that follows the replay.</param>
    /// <returns>True if there is one. A failing lookup throws; what that means is the caller's to decide.</returns>
    internal static async Task<bool> HaveEventsFrom(EventSequenceNumber from, IObserver observer, IStorage storage, ObserverKey observerKey, ObserverReaderScope readerScope, IEnumerable<Key>? replayingPartitions = null)
    {
        var failedPartitions = (await observer.GetFailedPartitionKeys()).Concat(replayingPartitions ?? []).ToHashSet();
        var index = await storage
            .GetEventStore(observerKey.EventStore)
            .GetNamespace(observerKey.Namespace)
            .ObserverKeyIndexes
            .GetFor(observerKey, readerScope);

        await foreach (var key in index.GetKeys(from))
        {
            if (!failedPartitions.Contains(key)) return true;
        }

        return false;
    }
}
