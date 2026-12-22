// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// The rule every sink follows to write a read model exactly once per event, whatever it stores the read model in.
/// </summary>
/// <remarks>
/// <para>
/// A projection that collapses several event sources onto one document (a constant key, or a key read from event content)
/// is delivered each partition's events in order, but partitions overtake each other when one fails and is retried. The
/// document's own watermark therefore cannot say whether an event was applied; a position kept for each partition can.
/// </para>
/// <para>
/// The rule is one decision: an event at or below the partition's recorded position was applied already and is skipped, anything
/// else is written and its position recorded. It only holds when the write and the record commit or roll back together, so the
/// caller runs this inside the transaction (or under the lock) it writes the document in.
/// </para>
/// </remarks>
public static class ExactlyOnceApplication
{
    /// <summary>
    /// Writes an event's changes unless the partition's recorded position shows they were applied already.
    /// </summary>
    /// <param name="positions">The positions, bound to the transaction the document is written in.</param>
    /// <param name="readModel">The read model written.</param>
    /// <param name="partition">The partition (the event source) the event belongs to.</param>
    /// <param name="eventSequenceNumber">The sequence number of the event.</param>
    /// <param name="write">Writes the document; only called when the event has not been applied.</param>
    /// <returns><see langword="true"/> when the event was written; <see langword="false"/> when it had been applied already.</returns>
    public static Task<bool> ApplyOnce(
        IAppliedPositions positions,
        ReadModelIdentifier readModel,
        Key partition,
        EventSequenceNumber eventSequenceNumber,
        Func<Task> write) =>
        ApplyOnce(positions, readModel, partition, eventSequenceNumber, write, claimBeforeWrite: false);

    /// <summary>
    /// Writes an event once, optionally claiming its position before touching the read-model rows.
    /// </summary>
    /// <param name="positions">The positions bound to the transaction.</param>
    /// <param name="readModel">The read model written.</param>
    /// <param name="partition">The partition of the incoming event.</param>
    /// <param name="eventSequenceNumber">The position of the incoming event.</param>
    /// <param name="write">The write to make for an unapplied event.</param>
    /// <param name="claimBeforeWrite">Whether to claim the position before the write; the claim still commits with the write.</param>
    /// <returns>Whether the event was written.</returns>
    internal static async Task<bool> ApplyOnce(
        IAppliedPositions positions,
        ReadModelIdentifier readModel,
        Key partition,
        EventSequenceNumber eventSequenceNumber,
        Func<Task> write,
        bool claimBeforeWrite)
    {
        var applied = await positions.Get(readModel, partition);
        if (applied.IsActualValue && applied >= eventSequenceNumber)
        {
            return false;
        }

        if (claimBeforeWrite)
        {
            await positions.Record(readModel, partition, eventSequenceNumber);
            await write();
        }
        else
        {
            await write();
            await positions.Record(readModel, partition, eventSequenceNumber);
        }
        return true;
    }
}
