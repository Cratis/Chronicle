// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// Defines what a sink keeps to write a read model exactly once: the last event sequence number it applied for each partition.
/// </summary>
/// <remarks>
/// <para>
/// This is the storage half of <see cref="ExactlyOnceApplication"/>, which holds the rule. A sink implements it over whatever it
/// can commit atomically with the read model document: a MongoDB collection written in the same transaction, a table in the same
/// database transaction, a dictionary under the same lock. An implementation is bound to the transaction the document is written
/// in, so a position it records is committed or rolled back together with the document.
/// </para>
/// <para>
/// A sink that cannot make that guarantee must say so through <see cref="ISink.CanGuaranteeExactlyOnceWrites"/>.
/// </para>
/// </remarks>
public interface IAppliedPositions
{
    /// <summary>
    /// Gets the last event sequence number applied for a partition of a read model.
    /// </summary>
    /// <param name="readModel">The read model written.</param>
    /// <param name="partition">The partition (the event source) the events belong to.</param>
    /// <returns>The last applied <see cref="EventSequenceNumber"/>, or <see cref="EventSequenceNumber.Unavailable"/> when nothing was applied.</returns>
    Task<EventSequenceNumber> Get(ReadModelIdentifier readModel, Key partition);

    /// <summary>
    /// Records that an event of a partition was applied. A position never moves backwards.
    /// </summary>
    /// <param name="readModel">The read model written.</param>
    /// <param name="partition">The partition (the event source) the event belongs to.</param>
    /// <param name="eventSequenceNumber">The sequence number of the applied event.</param>
    /// <returns>Awaitable task.</returns>
    Task Record(ReadModelIdentifier readModel, Key partition, EventSequenceNumber eventSequenceNumber);
}
