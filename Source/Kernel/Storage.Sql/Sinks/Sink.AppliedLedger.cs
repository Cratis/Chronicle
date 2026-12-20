// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Cratis.Chronicle.Storage.Sql.Schema;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <content>
/// The part of <see cref="Sink"/> that claims an applied position in the same transaction as the event's writes.
/// </content>
public partial class Sink
{
    int _appliedLedgerReady;
    int _appliedLedgerVerified;

    /// <inheritdoc/>
    /// <remarks>
    /// Composite-key SQL projections stay on their existing write path until their post-commit key stamp is atomic.
    /// </remarks>
    public bool SupportsExactlyOnceJoinWrites => _compositeKey is null && !_columns.Any(column => column.IsCompositeKey);

    /// <inheritdoc/>
    public async Task ClearAppliedPartition(Key partition)
    {
        await EnsureLayout();
        if (!SupportsExactlyOnceJoinWrites)
        {
            return;
        }

        await using var scope = await OpenActiveScope();
        var context = scope.DbContext;
        await EnsureAppliedLedger(context);
        var hash = SinkAppliedPartition.Hash(partition.ToString());
        await AppliedPartitionsFor(context, context.TableName).Where(entry => entry.PartitionHash == hash).ExecuteDeleteAsync();
    }

    static IQueryable<SinkAppliedPartition> AppliedPartitionsFor(ReadModelDbContext context, string table) =>
        context.SinkAppliedPartitions.Where(entry => entry.ReadModel == table);

    static async Task ClaimAppliedPartition(ReadModelDbContext context, SinkAppliedPartition claim)
    {
        var partition = AppliedPartitionsFor(context, claim.ReadModel).Where(entry => entry.PartitionHash == claim.PartitionHash);
        if (await partition.Where(entry => entry.SequenceNumber < claim.SequenceNumber)
            .ExecuteUpdateAsync(set => set.SetProperty(entry => entry.SequenceNumber, claim.SequenceNumber)) > 0)
        {
            return;
        }

        var existing = await partition.Select(entry => (long?)entry.SequenceNumber).SingleOrDefaultAsync();
        if (existing >= claim.SequenceNumber)
        {
            throw new AppliedPartitionSuperseded();
        }

        if (existing.HasValue)
        {
            // A lower position was inserted between the conditional update and the read.
            throw new CycleRerun();
        }

        // A concurrent first write can win this insert after the check. The existing cycle retry
        // rolls back the whole transaction on a duplicate key and claims again on current state.
        context.SinkAppliedPartitions.Add(claim);
        await context.SaveChangesAsync();
    }

    SinkAppliedPartition? AppliedClaim(string table, Key key, AppendedEvent? incoming, EventSequenceNumber sequenceNumber)
    {
        if (incoming is null || !SupportsExactlyOnceJoinWrites || key.Kind == KeyKind.Composite)
        {
            return null;
        }

        // Future resolution can advance the read-model write watermark. The claim belongs to
        // the incoming event, not to any later future whose changes were folded into the write.
        var original = incoming.Context.SequenceNumber;
        var position = original.IsActualValue ? original : sequenceNumber;
        var partition = incoming.Context.EventSourceId.Value;
        return new(table, SinkAppliedPartition.Hash(partition), partition, SinkAppliedPartition.OrderedPosition(position.Value));
    }

    async Task EnsureAppliedLedger(ReadModelDbContext context)
    {
        if (SinkCycleReceiptSchema.IsVerify(context))
        {
            if (Volatile.Read(ref _appliedLedgerVerified) == 0)
            {
                await SinkAppliedLedgerSchema.Validate(context);
                Volatile.Write(ref _appliedLedgerVerified, 1);
            }

            return;
        }

        if (Volatile.Read(ref _appliedLedgerReady) == 0)
        {
            await using var scope = await _database.ReadModelTable(_eventStoreName, _namespace, context.TableName, _columns, ConnectionPurpose.Schema, ProvenanceTarget);
            await SinkAppliedLedgerSchema.Provision(scope.DbContext);
            Volatile.Write(ref _appliedLedgerReady, 1);
        }
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1064:Exceptions should be public", Justification = "Internal cycle control flow, caught inside the sink, not a public exception contract.")]
    sealed class AppliedPartitionSuperseded : Exception;
}
