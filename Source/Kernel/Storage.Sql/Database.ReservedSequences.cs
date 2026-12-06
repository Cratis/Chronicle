// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;

namespace Cratis.Chronicle.Storage.Sql;

public partial class Database
{
    readonly ConcurrentDictionary<(string EventStore, string Namespace, string EventSequence), bool> _verifiedEventSequenceTables = new();
    SqlReservedEventSequenceIds? _reservedEventSequenceIds;

    /// <summary>
    /// Refuses to open, create or migrate the table of an event sequence whose identifier the database resolves to a built-in sequence.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The namespace.</param>
    /// <param name="eventSequenceName">The event sequence identifier, which is also the table name.</param>
    /// <returns>An awaitable task.</returns>
    /// <exception cref="ReservedEventSequenceName">The identifier is not exactly a built-in one but resolves to the same storage.</exception>
    /// <remarks>
    /// This is where an identifier turns into a physical table, so every path (activation reads, appends, reindexing) passes
    /// it before anything is provisioned. Only a positive answer is remembered; a failure to resolve fails the call.
    /// </remarks>
    async Task RefuseWhenSharingTableWithBuiltIn(EventStoreName eventStore, EventStoreNamespaceName @namespace, string eventSequenceName)
    {
        if (SqlReservedEventSequenceIds.IsFixedKernelId(eventSequenceName)) return;
        var key = (eventStore.Value, @namespace.Value, eventSequenceName);
        if (_verifiedEventSequenceTables.ContainsKey(key)) return;

        _reservedEventSequenceIds ??= new SqlReservedEventSequenceIds(this);
        var destination = await _reservedEventSequenceIds.WellKnownDestinationOf(eventStore, @namespace, new EventSequenceId(eventSequenceName));
        if (destination is not null) throw new ReservedEventSequenceName(new EventSequenceId(eventSequenceName));
        _verifiedEventSequenceTables[key] = true;
    }
}
