// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Storage.EventSequences;

/// <summary>
/// Defines the event sequence identifiers the active storage provider keeps for its own data.
/// </summary>
public interface IReservedEventSequenceIds
{
    /// <summary>
    /// Determines whether an event sequence with the given identifier would share storage with internal data.
    /// </summary>
    /// <param name="eventSequenceId">The <see cref="EventSequenceId"/> to check.</param>
    /// <returns>True when the identifier equals (ignoring case) a collection or table name the provider keeps for itself, or ends with a suffix the provider derives per event sequence or read model; otherwise false.</returns>
    bool IsReserved(EventSequenceId eventSequenceId);

    /// <summary>
    /// Finds the built-in event sequence whose storage, or row keys, the given identifier resolves to under the provider's own comparison rules.
    /// </summary>
    /// <param name="eventStore">The event store the sequence belongs to.</param>
    /// <param name="namespace">The namespace the sequence belongs to.</param>
    /// <param name="eventSequenceId">The <see cref="EventSequenceId"/> to resolve.</param>
    /// <returns>The built-in <see cref="EventSequenceId"/> (event log, system, outbox or inbox) it shares storage with, or null when it does not share storage with one.</returns>
    /// <exception cref="UnexpectedReservedDestinationAnswer">The provider gave an answer that cannot be interpreted.</exception>
    /// <remarks>
    /// An identifier that is exactly a canonical kernel one (event log, system, outbox, the virtual inbox, or the inbox prefix followed by the exact name of an event store) resolves to null: it is the built-in sequence itself.
    /// Every other identifier is compared in full, with the provider's own comparison rules, against the canonical ones.
    /// Any failure must surface as an exception, never as null.
    /// </remarks>
    Task<EventSequenceId?> WellKnownDestinationOf(EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId);
}
