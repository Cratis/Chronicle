// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Storage.InMemory;

/// <summary>
/// Represents the in-memory implementation of <see cref="IReservedEventSequenceIds"/>.
/// </summary>
/// <remarks>
/// The in-memory provider has no physical collection or table names, so no event sequence identifier is reserved, and an identifier only shares storage with a built-in sequence when it is that sequence (or an inbox, by prefix); keys compare ordinally.
/// </remarks>
public class InMemoryReservedEventSequenceIds : IReservedEventSequenceIds
{
    /// <inheritdoc/>
    public bool IsReserved(EventSequenceId eventSequenceId) => false;

    /// <inheritdoc/>
    public Task<EventSequenceId?> WellKnownDestinationOf(EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId)
    {
        var value = eventSequenceId.Value;
        EventSequenceId? destination = null;
        if (string.Equals(value, EventSequenceId.Log.Value, StringComparison.Ordinal)) destination = EventSequenceId.Log;
        else if (string.Equals(value, EventSequenceId.System.Value, StringComparison.Ordinal)) destination = EventSequenceId.System;
        else if (string.Equals(value, EventSequenceId.Outbox.Value, StringComparison.Ordinal)) destination = EventSequenceId.Outbox;
        else if (value.StartsWith(EventSequenceId.InboxPrefix, StringComparison.Ordinal)) destination = EventSequenceId.Inbox;
        return Task.FromResult(destination);
    }
}
