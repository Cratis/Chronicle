// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Globalization;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <content>
/// The positions for root-join cycles, scoped to the physical data being written instead of the logical read model.
/// </content>
public partial class Sink
{
    /// <summary>Gets a value indicating whether the layout needs no post-commit composite-key stamp.</summary>
    bool HasRootJoinLayout => _compositeKey is null && !_columns.Any(column => column.IsCompositeKey);

    /// <inheritdoc/>
    public async Task ClearAppliedPartition(Key partition, ProjectionSinkWriter writer)
    {
        if (!await CanGuaranteeExactlyOnceWrites(ExactlyOnceWrite.RootJoins))
        {
            return;
        }

        await using var scope = await OpenActiveScope();
        var partitionKey = RootJoinPartitionKey(partition, writer);
        await RootJoinPositionsFor(scope.DbContext, scope.DbContext.TableName)
            .Where(position => position.PartitionKey == partitionKey).ExecuteDeleteAsync();
    }

    /// <inheritdoc/>
    public async Task<SinkWriteResult> ApplyRootJoinChanges(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, ProjectionSinkWriter writer)
    {
        if (RootJoinClaim(key, changeset.Incoming, eventSequenceNumber) is { } claim &&
            await CanGuaranteeExactlyOnceWrites(ExactlyOnceWrite.RootJoins))
        {
            await using var scope = await OpenActiveScope();
            var write = new CycleWrite
            {
                Scope = scope,
                Key = key,
                Id = GetIdString(key),
                Changeset = changeset,
                SequenceNumber = eventSequenceNumber,
                Mode = SinkWriteMode.Always
            };
            return await ApplyCycle(write, (claim.Partition, claim.Position, writer));
        }

        return await ApplyChangesWithResult(key, changeset, eventSequenceNumber, SinkWriteMode.Always);
    }

    /// <summary>
    /// Gets the key identifying the position of a partition for one projection and event sequence.
    /// </summary>
    /// <param name="partition">The observer partition.</param>
    /// <param name="writer">The projection and sequence owning the position.</param>
    /// <returns>The digest used as partition key.</returns>
    internal static string RootJoinPartitionKey(Key partition, ProjectionSinkWriter writer)
    {
        var projection = writer.ProjectionId.Value;
        var sequence = writer.EventSequenceId.Value;

        // Length prefixes keep the three values unambiguous even when their text contains separators.
        return SinkAppliedPosition.Digest(string.Create(CultureInfo.InvariantCulture, $"{projection.Length}:{projection}{sequence.Length}:{sequence}{partition}"));
    }

    static string RootJoinContainerKey(string table) =>
        // Document keys contain only hex digits. Join keys have a distinct prefix and fit the same indexed column.
        $"J{SinkAppliedPosition.Digest(table)[..63]}";

    static IQueryable<SinkAppliedPosition> RootJoinPositionsFor(ReadModelDbContext context, string table)
    {
        var key = RootJoinContainerKey(table);
        return context.SinkAppliedPositions.Where(position => position.ReadModelKey == key);
    }

    static Task<int> MoveRootJoinPositions(ReadModelDbContext context, string from, string to)
    {
        var key = RootJoinContainerKey(to);
        return RootJoinPositionsFor(context, from).ExecuteUpdateAsync(set => set
            .SetProperty(position => position.ReadModelKey, key)
            .SetProperty(position => position.ReadModel, to));
    }

    static (Key Partition, EventSequenceNumber Position)? RootJoinClaim(Key key, AppendedEvent? incoming, EventSequenceNumber sequenceNumber)
    {
        if (!sequenceNumber.IsActualValue)
        {
            return null;
        }

        if (incoming is null || key.Kind == KeyKind.Composite)
        {
            return null;
        }

        // Future resolution can advance the row's watermark, but the claim belongs to the incoming event.
        var original = incoming.Context.SequenceNumber;
        return ((Key)incoming.Context.EventSourceId, original.IsActualValue ? original : sequenceNumber);
    }

    /// <summary>
    /// Root-join ledger for the live or replay table bound to the write context.
    /// </summary>
    /// <param name="context">The context bound to the live or replay table.</param>
    /// <param name="writer">The projection and sequence owning the applied positions.</param>
    sealed class RootJoinPositions(ReadModelDbContext context, ProjectionSinkWriter writer) : IAppliedPositions
    {
        public async Task<EventSequenceNumber> Get(Key partition)
        {
            var stored = await For(partition).Select(position => (long?)position.EventSequenceNumber).SingleOrDefaultAsync();
            return stored is { } value ? (EventSequenceNumber)(unchecked((ulong)value) ^ (1UL << 63)) : EventSequenceNumber.Unavailable;
        }

        public async Task Record(Key partition, EventSequenceNumber eventSequenceNumber)
        {
            // Bias the bits so SQL signed comparisons preserve the unsigned event order. Document positions are unchanged.
            var stored = unchecked((long)(eventSequenceNumber.Value ^ (1UL << 63)));
            var positions = For(partition);
            if (await positions.Where(position => position.EventSequenceNumber < stored)
                .ExecuteUpdateAsync(set => set.SetProperty(position => position.EventSequenceNumber, stored)) > 0)
            {
                return;
            }

            if (await positions.AnyAsync())
            {
                // A writer claimed this partition after Get. Roll this attempt back and check the new position.
                throw new CycleRerun();
            }

            var table = context.TableName;
            context.SinkAppliedPositions.Add(new(RootJoinContainerKey(table), RootJoinPartitionKey(partition, writer), table, $"{partition}", stored));
            await context.SaveChangesAsync();
        }

        IQueryable<SinkAppliedPosition> For(Key partition)
        {
            var key = RootJoinPartitionKey(partition, writer);
            return RootJoinPositionsFor(context, context.TableName).Where(position => position.PartitionKey == key);
        }
    }
}
