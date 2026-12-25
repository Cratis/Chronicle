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
            DatabaseType.SqlServer => context.Database.SqlQuery<int>($"SELECT 1 AS [Value] WHERE OBJECT_ID(QUOTENAME({table}), 'U') IS NOT NULL").AnyAsync(),
            _ => TableExists(context.Database, databaseType, table)
        };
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

    AppliedPositions PositionsOf(ReadModelDbContext context, string table) => new(
        context,
        _readModelIdentifier,
        SinkAppliedPosition.DestinationPrefix(_eventStoreName.Value, _namespace.Value, PrimaryKeyNames.TableIdentifier(context.Database.GetDatabaseType(), table)));

    /// <summary>
    /// Moves the positions of the replay table to the primary table, inside the transaction that renames the tables.
    /// </summary>
    /// <param name="context">The context whose transaction renames the tables.</param>
    /// <param name="replayName">The replay table.</param>
    /// <param name="backupName">The physical table that now holds the old primary's rows.</param>
    /// <returns>Awaitable task.</returns>
    async Task PromoteAppliedPositions(ReadModelDbContext context, string replayName, string backupName)
    {
        if (!await HasAppliedPositionsTable(context))
        {
            return;
        }

        var primary = PositionsOf(context, _tableName);
        await primary.Clear();
        await primary.ClearFromEarlierReleases();
        await PositionsOf(context, replayName).MoveTo(primary);

        // Join positions move with both tables. Preserve the existing key of the live table
        // on upgrade, but use the actual shortened names of the replay and backup tables.
        await RootJoinPositionsFor(context, backupName).ExecuteDeleteAsync();
        await MoveRootJoinPositions(context, _tableName, backupName);
        await MoveRootJoinPositions(context, replayName, _tableName);
    }

    async Task ClearDroppedTablePositions(ReadModelDbContext context, string physicalName, string revertName, string truncatedName)
    {
        await RootJoinPositionsFor(context, physicalName).ExecuteDeleteAsync();
        if (physicalName == truncatedName && physicalName != revertName)
        {
            // Older releases keyed the root-join ledger of a truncated table by the requested name.
            await RootJoinPositionsFor(context, revertName).ExecuteDeleteAsync();
        }

        var positions = PositionsOf(context, physicalName);
        await positions.Clear();
        if (string.Equals(revertName, _tableName, StringComparison.Ordinal))
        {
            await positions.ClearFromEarlierReleases();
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

        // One reading of the name decides both the table and the positions, so a replay that ends meanwhile cannot separate them.
        var table = ActiveTableName;
        await using var scope = await OpenScope(table);
        var context = scope.DbContext;
        EnsureKeyCanBeUsed(context, id);
        context.Database.AutoSavepointsEnabled = false;
        var positions = PositionsOf(context, table);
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
                        if (await positions.TryClaim(partition, eventSequenceNumber))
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

    /// <summary>
    /// The positions of one destination, reached through the transaction of the context.
    /// </summary>
    /// <param name="context">The context to read and write through.</param>
    /// <param name="readModel">The read model the destination holds.</param>
    /// <param name="destinationPrefix">What the keys of the destination start with.</param>
    sealed class AppliedPositions(ReadModelDbContext context, ReadModelIdentifier readModel, string destinationPrefix)
    {
        readonly string _readModelKey = SinkAppliedPosition.Digest(readModel.Value);
        readonly string _destinationPrefix = destinationPrefix;

        IQueryable<SinkAppliedPosition> OfReadModel => context.SinkAppliedPositions.Where(position => position.ReadModelKey == _readModelKey);

        IQueryable<SinkAppliedPosition> OfDestination => OfReadModel.Where(position => position.PartitionKey.StartsWith(_destinationPrefix));

        public Task<int> Clear() => OfDestination.ExecuteDeleteAsync();

        /// <summary>
        /// Deletes the positions of earlier releases, which do not tell which destination they belong to.
        /// </summary>
        /// <returns>The number of deleted positions.</returns>
        /// <remarks>
        /// This release ignores them, but an earlier one would use them after a rollback, and hide events from the replaced documents.
        /// </remarks>
        public Task<int> ClearFromEarlierReleases() =>
            OfReadModel.Where(position => !position.PartitionKey.StartsWith(SinkAppliedPosition.DestinationMarker)).ExecuteDeleteAsync();

        public Task<int> MoveTo(AppliedPositions target)
        {
            var prefix = target._destinationPrefix;
#pragma warning disable CA1845 // EF translates the expression to SQL, and it cannot translate spans.
            return OfDestination.ExecuteUpdateAsync(setters =>
                setters.SetProperty(position => position.PartitionKey, position => prefix + position.PartitionKey.Substring(prefix.Length)));
#pragma warning restore CA1845
        }

        public async Task<bool> TryClaim(Key partition, EventSequenceNumber eventSequenceNumber)
        {
            var partitionKey = SinkAppliedPosition.PartitionKeyIn(_destinationPrefix, $"{partition}");
            var stored = SinkCycleReceipt.ToStored(eventSequenceNumber.Value);
            var positions = OfReadModel.Where(position => position.PartitionKey == partitionKey);

            if (await AdvanceEarlierPosition(positions, stored) > 0)
            {
                return true;
            }

            if (await HasPositionAtOrAbove(positions, stored))
            {
                return false;
            }

            // A lower position can appear after the update missed. Inserting then collides on the key and reruns the claim.
            context.SinkAppliedPositions.Add(new SinkAppliedPosition(_readModelKey, partitionKey, readModel.Value, $"{partition}", stored));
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
    }
}
