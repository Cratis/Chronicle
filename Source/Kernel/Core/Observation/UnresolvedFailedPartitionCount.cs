// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Queries.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Represents how many failed partitions are unresolved in an application namespace.
/// </summary>
/// <param name="Namespace">The namespace the count is for.</param>
/// <param name="Count">The number of unresolved failed partitions.</param>
[ReadModel]
public record UnresolvedFailedPartitionCount(string Namespace, long Count)
{
    const int MaximumConcurrentNamespaceReads = 8;

    /// <summary>
    /// Gets the number of unresolved failed partitions per application namespace in an event store.
    /// </summary>
    /// <param name="eventStore">The event store the failed partitions are for.</param>
    /// <param name="storage">The <see cref="IStorage"/> holding the failed partitions.</param>
    /// <returns>A count for each application namespace.</returns>
    public static async Task<IEnumerable<UnresolvedFailedPartitionCount>> CountUnresolvedFailedPartitions(EventStoreName eventStore, IStorage storage)
    {
        var eventStoreStorage = storage.GetEventStore(eventStore);
        var namespaces = (await eventStoreStorage.Namespaces.GetAll()).Select(state => state.Name)
            .Where(name => !BranchScope.IsScoped(name)).ToArray();
        var counts = new UnresolvedFailedPartitionCount[namespaces.Length];
        await Parallel.ForEachAsync(
            Enumerable.Range(0, namespaces.Length),
            new ParallelOptions { MaxDegreeOfParallelism = MaximumConcurrentNamespaceReads },
            async (index, _) =>
            {
                var @namespace = namespaces[index];
                var count = await eventStoreStorage.GetNamespace(@namespace).FailedPartitions.CountUnresolved();
                counts[index] = new(@namespace.Value, count);
            });
        return counts;
    }
}
