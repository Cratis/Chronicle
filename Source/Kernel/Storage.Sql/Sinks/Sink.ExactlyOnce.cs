// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Arc.Connections;
using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Cratis.Chronicle.Storage.Sql.Schema;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <content>
/// The <see cref="SinkWriteMode.ExactlyOnce"/> part of the <see cref="Sink"/>: a row several event sources write is updated in the
/// same transaction that records the event applied for the partition.
/// </content>
public partial class Sink
{
    int _positionsReady;

    /// <inheritdoc/>
    /// <remarks>
    /// True once the table of applied positions exists. In Migrate it is created on first use; in Verify it must have been provisioned
    /// offline, and when it was not the sink says no so that the kernel reports the projection instead of counting twice.
    /// </remarks>
    public async Task<bool> CanGuaranteeExactlyOnceWrites(ExactlyOnceWrite write)
    {
        if (write == ExactlyOnceWrite.RootJoins)
        {
            await EnsureLayout();
            if (!HasRootJoinLayout)
            {
                return false;
            }
        }

        return await EnsureAppliedPositions();
    }

    static bool IsExactlyOnceWrite(IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber) =>
        eventSequenceNumber.IsActualValue && !changeset.HasBeenRemoved() && !changeset.HasJoined() && !IsMultiWrite(changeset.Changes);

    /// <summary>
    /// Finds the table of applied positions the way the unqualified ledger statements do. The database may resolve that name outside
    /// the current schema, and missing the table there would leave positions that suppress the events of a rebuild.
    /// </summary>
    /// <param name="context">The context whose connection resolves the name.</param>
    /// <returns>True when the ledger statements would find the table; otherwise false.</returns>
    static Task<bool> HasAppliedPositionsTable(ReadModelDbContext context)
    {
        var table = context.Model.FindEntityType(typeof(SinkAppliedPosition))!.GetTableName()!;
        var databaseType = context.Database.GetDatabaseType();
        return databaseType switch
        {
            DatabaseType.PostgreSql => context.Database.SqlQuery<int>($"SELECT 1 AS \"Value\" WHERE to_regclass(quote_ident({table}::text)) IS NOT NULL").AnyAsync(),
            DatabaseType.SqlServer => context.Database.SqlQuery<int>($"SELECT 1 AS [Value] WHERE OBJECT_ID(QUOTENAME({table})) IS NOT NULL").AnyAsync(),
            _ => TableExists(context.Database, databaseType, table)
        };
    }

    static Task<int> DeleteAppliedPositions(ReadModelDbContext context, ReadModelIdentifier readModel)
    {
        var readModelKey = SinkAppliedPosition.Digest(readModel.Value);
        return context.SinkAppliedPositions.Where(position => position.ReadModelKey == readModelKey).ExecuteDeleteAsync();
    }

    async Task<bool> EnsureAppliedPositions()
    {
        if (Volatile.Read(ref _positionsReady) == 1)
        {
            return true;
        }

        try
        {
            await using var scope = await _database.ReadModelTable(_eventStoreName, _namespace, ActiveTableName, _columns, ConnectionPurpose.Schema, ProvenanceTarget);
            await scope.DbContext.EnsureSinkAppliedPositions();
            Volatile.Write(ref _positionsReady, 1);
            return true;
        }
        catch (SchemaNotCurrent exception)
        {
            _logger.AppliedPositionsUnavailable(_tableName, string.Join("; ", exception.Pending));
            return false;
        }
    }

    /// <summary>
    /// Applies a change only if it can claim the incoming position for the partition.
    /// </summary>
    /// <param name="key">The read model key.</param>
    /// <param name="changeset">The changes to apply.</param>
    /// <param name="eventSequenceNumber">The incoming event sequence number.</param>
    /// <returns>The outcome of the write.</returns>
    /// <remarks>
    /// SQL claims before changing the read model, rather than using <see cref="ExactlyOnceApplication"/>:
    /// at read committed isolation an unlocked position read cannot prevent an older writer from overwriting a newer one.
    /// The claim and read model write commit together, so a failed write also rolls back its claim.
    /// </remarks>
    async Task<SinkWriteResult> ApplyExactlyOnce(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber)
    {
        var changes = changeset.Changes.Where(change => change is not Joined and not ChildRemovedFromAll).ToArray();
        if (changes.Length == 0)
        {
            return _appliedWrite;
        }

        var id = GetIdString(key);
        var partition = changeset.Incoming is { } incoming ? (Key)incoming.Context.EventSourceId : key;
        await using var scope = await OpenActiveScope();
        var context = scope.DbContext;
        EnsureKeyCanBeUsed(context, id);
        context.Database.AutoSavepointsEnabled = false;
        var strategy = context.Database.CreateExecutionStrategy();
        var applied = false;
        var reruns = 0;
        while (true)
        {
            try
            {
                await strategy.ExecuteInTransactionAsync(
                    async () =>
                    {
                        // A retry after a lost commit acknowledgment finds the position it recorded and applies nothing again.
                        applied = false;
                        context.ChangeTracker.Clear();
                        if (await new AppliedPositions(context).TryClaim(_readModelIdentifier, partition, eventSequenceNumber))
                        {
                            var entry = await GetOrAttachEntity(scope, id, key);
                            ApplyChangesToEntity(entry, changes, key.ArrayIndexers);
                            AdvanceLastHandledSequenceNumber(entry, eventSequenceNumber);
                            await context.SaveChangesAsync();
                            await _compositeKeyShadow.Stamp(context, key, id, _logger);
                            applied = true;
                        }
                    },
                    () => Task.FromResult(false));
                break;
            }
            catch (DbUpdateException exception) when (IsUniqueViolation(exception) && ++reruns <= MaxInsertRaceReruns)
            {
                // Another writer inserted the position or read model first; rerun the claim after rollback.
                _telemetry.RecoveredCollision("read-model");
            }
        }

        return applied ? _appliedWrite : SinkWriteResult.Superseded;
    }

    sealed class AppliedPositions(ReadModelDbContext context)
    {
        public async Task<bool> TryClaim(ReadModelIdentifier readModel, Key partition, EventSequenceNumber eventSequenceNumber)
        {
            var (readModelKey, partitionKey) = KeysOf(readModel, partition);
            var stored = SinkCycleReceipt.ToStored(eventSequenceNumber.Value);
            var positions = context.SinkAppliedPositions.Where(position => position.ReadModelKey == readModelKey && position.PartitionKey == partitionKey);

            if (await AdvanceEarlierPosition(positions, stored) > 0)
            {
                return true;
            }

            if (await HasPositionAtOrAbove(positions, stored))
            {
                return false;
            }

            // A lower position can appear after the update missed. Inserting then collides on the key and reruns the claim.
            context.SinkAppliedPositions.Add(new SinkAppliedPosition(readModelKey, partitionKey, readModel.Value, $"{partition}", stored));
            await context.SaveChangesAsync();
            return true;
        }

        /// <summary>
        /// Advances a position earlier than the incoming position in unsigned order.
        /// </summary>
        /// <param name="positions">The positions for the partition.</param>
        /// <param name="stored">The incoming sequence number reinterpreted as a signed value.</param>
        /// <returns>The number of updated positions.</returns>
        /// <remarks>
        /// The signed column keeps the original unsigned bits, so negative values represent the upper half of the sequence range.
        /// </remarks>
        static Task<int> AdvanceEarlierPosition(IQueryable<SinkAppliedPosition> positions, long stored) =>
            (stored < 0
                ? positions.Where(position => position.EventSequenceNumber >= 0 || position.EventSequenceNumber < stored)
                : positions.Where(position => position.EventSequenceNumber >= 0 && position.EventSequenceNumber < stored))
            .ExecuteUpdateAsync(setters => setters.SetProperty(position => position.EventSequenceNumber, stored));

        static Task<bool> HasPositionAtOrAbove(IQueryable<SinkAppliedPosition> positions, long stored) =>
            stored < 0
                ? positions.AnyAsync(position => position.EventSequenceNumber < 0 && position.EventSequenceNumber >= stored)
                : positions.AnyAsync(position => position.EventSequenceNumber < 0 || position.EventSequenceNumber >= stored);

        static (string ReadModelKey, string PartitionKey) KeysOf(ReadModelIdentifier readModel, Key partition) =>
            (SinkAppliedPosition.Digest(readModel.Value), SinkAppliedPosition.Digest($"{partition}"));
    }
}
