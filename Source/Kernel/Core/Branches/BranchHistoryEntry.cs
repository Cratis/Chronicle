// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Queries.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Grpc;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Represents one lifecycle event of a rehearsal or branch: it was registered, started, renewed, warned about, expired,
/// merged, discarded or purged.
/// </summary>
/// <param name="SequenceNumber">The sequence number of the event in the namespace's system event sequence.</param>
/// <param name="EventType">The name of the lifecycle event, such as <c language="text">BranchMerged</c>.</param>
/// <param name="Occurred">When it occurred.</param>
/// <param name="Content">The content of the event, as JSON.</param>
[ReadModel]
[StoreAccess(StoreAccess.Read)]
[BelongsTo(WellKnownServices.Branches)]
public record BranchHistoryEntry(
    ulong SequenceNumber,
    string EventType,
    DateTimeOffset Occurred,
    string Content)
{
    /// <summary>
    /// Get the lifecycle events of a rehearsal or branch, in the order they occurred.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/>.</param>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/>; a rehearsal or branch reads the history kept by the namespace it belongs to.</param>
    /// <param name="name">The <see cref="BranchName"/>.</param>
    /// <param name="id">The <see cref="BranchId"/>.</param>
    /// <param name="storage">The <see cref="IStorage"/> holding the namespace's system event sequence.</param>
    /// <returns>The lifecycle events.</returns>
    /// <remarks>
    /// The branch catalog appends every lifecycle event to the system event sequence of the namespace, with the event source
    /// '{name}/{id}' (<see cref="BranchHistoryEntryConverters.EventSourceFor"/>).
    /// </remarks>
    public static async Task<IEnumerable<BranchHistoryEntry>> GetBranchHistory(EventStoreName eventStore, EventStoreNamespaceName @namespace, BranchName name, BranchId id, IStorage storage)
    {
        var sequence = storage.GetEventStore(eventStore).GetNamespace(BranchScope.NamespaceOf(@namespace)).GetEventSequence(EventSequenceId.System);
        using var cursor = await sequence.GetFromSequenceNumber(EventSequenceNumber.First, BranchHistoryEntryConverters.EventSourceFor(name, id));
        var entries = new List<BranchHistoryEntry>();
        while (await cursor.MoveNext())
        {
            entries.AddRange(cursor.Current.Select(BranchHistoryEntryConverters.ToBranchHistoryEntry));
        }

        return entries;
    }
}
