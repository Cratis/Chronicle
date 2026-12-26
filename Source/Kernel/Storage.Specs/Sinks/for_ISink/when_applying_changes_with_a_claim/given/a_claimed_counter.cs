// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_with_a_claim.given;

/// <summary>
/// Creates distinct deliveries for one keyed counter.
/// </summary>
/// <typeparam name="THarness">The provider supplying the sink.</typeparam>
public abstract class a_claimed_counter<THarness> : for_ISink.given.an_accumulating_read_model<THarness>
    where THarness : ISinkHarness, new()
{
    /// <summary>
    /// Creates a claim for this counter.
    /// </summary>
    /// <param name="partition">The event's partition.</param>
    /// <param name="sequence">The event's position.</param>
    /// <param name="write">An optional write identity; defaults to the main write.</param>
    /// <param name="epoch">An optional replay epoch.</param>
    /// <returns>The claim requested by the delivery.</returns>
    protected static SinkWriteClaim Claim(string partition = "one", ulong sequence = 10, SinkClaimedWrite? write = null, ReplayEpoch? epoch = null) =>
        new(new("counter", "events"), partition, sequence, epoch, write ?? SinkClaimedWrite.Main);

    /// <summary>
    /// Delivers a claimed change to the counter.
    /// </summary>
    /// <param name="claim">The claim to record.</param>
    /// <param name="value">The counter value.</param>
    /// <returns>The durable write and claim outcomes.</returns>
    protected Task<SinkClaimResult> Deliver(SinkWriteClaim claim, int value) =>
        _sink.ApplyChangesWithClaim(_key, ChangesetSettingCountTo(value), claim.SequenceNumber, SinkWriteMode.Always, claim);
}
