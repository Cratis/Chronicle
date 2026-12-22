// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Arc.Connections;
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

    static bool IsMissingTable(Exception exception, string table)
    {
        for (var current = (Exception?)exception; current is not null; current = current.InnerException)
        {
            if (current.Message.Contains(table, StringComparison.Ordinal) &&
                (current.Message.Contains("no such table", StringComparison.OrdinalIgnoreCase) ||
                 current.Message.Contains("does not exist", StringComparison.OrdinalIgnoreCase) ||
                 current.Message.Contains("Invalid object name", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }

        return false;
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

    async Task ClearAppliedPositions()
    {
        try
        {
            await using var scope = await OpenScope(ActiveTableName);
            var readModelKey = SinkAppliedPosition.Digest(_readModelIdentifier.Value);
            await scope.DbContext.SinkAppliedPositions.Where(position => position.ReadModelKey == readModelKey).ExecuteDeleteAsync();
        }
        catch (Exception exception) when (IsMissingTable(exception, WellKnownTableNames.SinkAppliedPositions))
        {
            // No exactly-once write was ever made on this database, so there is nothing to forget.
        }
    }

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
                        context.ChangeTracker.Clear();
                        applied = await ExactlyOnceApplication.ApplyOnce(
                            new AppliedPositions(context),
                            _readModelIdentifier,
                            partition,
                            eventSequenceNumber,
                            async () =>
                            {
                                var entry = await GetOrAttachEntity(scope, id, key);
                                ApplyChangesToEntity(entry, changes, key.ArrayIndexers);
                                AdvanceLastHandledSequenceNumber(entry, eventSequenceNumber);
                                await context.SaveChangesAsync();
                                await _compositeKeyShadow.Stamp(context, key, id, _logger);
                            });
                    },
                    () => Task.FromResult(false));
                break;
            }
            catch (DbUpdateException exception) when (IsUniqueViolation(exception) && ++reruns <= MaxInsertRaceReruns)
            {
                // Another writer inserted the row first; the transaction is rolled back, so rerun and update what is there now.
                _telemetry.RecoveredCollision("read-model");
            }
        }

        return applied ? _appliedWrite : SinkWriteResult.Superseded;
    }

    sealed class AppliedPositions(ReadModelDbContext context) : IAppliedPositions
    {
        public async Task<EventSequenceNumber> Get(ReadModelIdentifier readModel, Key partition)
        {
            var (readModelKey, partitionKey) = KeysOf(readModel, partition);
            var stored = await context.SinkAppliedPositions
                .AsNoTracking()
                .Where(position => position.ReadModelKey == readModelKey && position.PartitionKey == partitionKey)
                .Select(position => (long?)position.EventSequenceNumber)
                .FirstOrDefaultAsync();
            return stored is { } value ? SinkCycleReceipt.FromStored(value) : EventSequenceNumber.Unavailable;
        }

        public async Task Record(ReadModelIdentifier readModel, Key partition, EventSequenceNumber eventSequenceNumber)
        {
            var (readModelKey, partitionKey) = KeysOf(readModel, partition);
            var stored = SinkCycleReceipt.ToStored(eventSequenceNumber.Value);
            var updated = await context.SinkAppliedPositions
                .Where(position => position.ReadModelKey == readModelKey && position.PartitionKey == partitionKey && position.EventSequenceNumber < stored)
                .ExecuteUpdateAsync(setters => setters.SetProperty(position => position.EventSequenceNumber, stored));
            if (updated > 0 || await context.SinkAppliedPositions.AnyAsync(position => position.ReadModelKey == readModelKey && position.PartitionKey == partitionKey))
            {
                return;
            }

            context.SinkAppliedPositions.Add(new SinkAppliedPosition(readModelKey, partitionKey, readModel.Value, $"{partition}", stored));
            await context.SaveChangesAsync();
        }

        static (string ReadModelKey, string PartitionKey) KeysOf(ReadModelIdentifier readModel, Key partition) =>
            (SinkAppliedPosition.Digest(readModel.Value), SinkAppliedPosition.Digest($"{partition}"));
    }
}
