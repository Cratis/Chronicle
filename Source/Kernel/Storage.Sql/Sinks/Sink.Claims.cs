// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using System.Dynamic;
using Cratis.Arc.Connections;
using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Cratis.Chronicle.Storage.Sql.Schema;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <content>
/// Stores each claim in the transaction that changes its keyed row.
/// </content>
public partial class Sink
{
    string? _claimsReadyTable;
    int _claimUnavailableLogged;

    enum ClaimAcquisition
    {
        Locked = 0,
        ExpectingInsert = 1,
        AlreadyClaimed = 2
    }

    /// <inheritdoc/>
    public async Task<SinkClaimResult> ApplyChangesWithClaim(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkWriteMode mode, SinkWriteClaim claim, bool immediately = false)
    {
        var table = ActiveTableName;
        var direct = changeset.Changes.Where(change => change is not Joined and not ChildRemovedFromAll).ToArray();
        if (!CanClaim(mode, changeset, direct) || !await EnsureClaimsTable(table))
        {
            return new(await ApplyChangesWithResult(key, changeset, eventSequenceNumber, mode), SinkClaimOutcome.NotStored);
        }

        var token = SinkClaims.Token(claim);
        await using var scope = await OpenScope(table);
        var id = GetIdString(key);
        EnsureKeyCanBeUsed(scope.DbContext, id);
        var storedKey = ClaimKey(scope.DbContext, key);
        var write = new CycleWrite { Scope = scope, Key = key, Id = id, Changeset = changeset, SequenceNumber = eventSequenceNumber, Mode = mode };
        DirectWriteOutcome outcome;
        try
        {
            outcome = await RunInCycleTransaction(
                scope,
                eventSequenceNumber,
                hasDirectChanges: true,
                () => ApplyClaimedCycle(write, direct, storedKey, token),
                () => RepairClaimsTable(table));
        }
        catch (Exception exception) when (exception is DbException or DbUpdateException or RetryLimitExceededException)
        {
            // Provider failures (notably constraint violations) can include key values in the message and inner exception.
            throw new SinkClaimTransactionFailed(exception);
        }

        if (outcome == DirectWriteOutcome.ClaimedWritten)
        {
            // The legacy stamp warnings include the row key and can attach an unredacted provider exception.
            await _compositeKeyShadow.Stamp(scope.DbContext, key, id, NullLogger<Sink>.Instance);
        }

        return new(outcome == DirectWriteOutcome.Superseded ? SinkWriteResult.Superseded : _appliedWrite, outcome switch
        {
            DirectWriteOutcome.ClaimedWritten => SinkClaimOutcome.Stored,
            DirectWriteOutcome.AlreadyClaimed => SinkClaimOutcome.AlreadyClaimed,
            _ => SinkClaimOutcome.NotStored
        });
    }

    /// <inheritdoc/>
    public async Task<bool> HasClaim(Key key, SinkWriteClaim claim)
    {
        await using var scope = await OpenClaimLookup();
        if (scope is null || SinkClaimsColumn.Collides(scope.DbContext))
        {
            return false;
        }

        try
        {
            var stored = await new SinkClaimsColumn(scope.DbContext).Read(ClaimKey(scope.DbContext, key));
            return stored.Claims?.Contains(SinkClaims.Token(claim), StringComparison.Ordinal) == true;
        }
        catch (Exception exception) when (SinkClaimsColumn.IsMissing(exception))
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public async Task ReleaseClaims(IReadOnlyCollection<Key> keys, IReadOnlyCollection<SinkWriteClaim> claims)
    {
        if (keys.Count == 0 || claims.Count == 0)
        {
            return;
        }

        await using var scope = await OpenClaimLookup();
        if (scope is null || SinkClaimsColumn.Collides(scope.DbContext))
        {
            return;
        }

        var column = new SinkClaimsColumn(scope.DbContext);
        var tokens = claims.Select(SinkClaims.Token).Distinct(StringComparer.Ordinal).ToArray();
        var sortedKeys = keys.OrderBy(GetIdString, StringComparer.Ordinal).Select(key => ClaimKey(scope.DbContext, key)).Distinct();
        try
        {
            foreach (var batch in sortedKeys.Chunk(500))
            {
                // Keep nested REPLACE expressions and the parameter count bounded on every provider.
                foreach (var group in tokens.Chunk(16))
                {
                    await column.Replace(batch, group);
                }
            }
        }
        catch (Exception exception) when (SinkClaimsColumn.IsMissing(exception))
        {
            // A table predating claims has nothing to release.
        }
    }

    [LoggerMessage(LogLevel.Warning, "The claim column or cycle receipt schema is unavailable for table {Table}. Applying changes without claims.")]
    static partial void ClaimUnavailable(ILogger logger, string table);

    static bool CanClaim(SinkWriteMode mode, IChangeset<AppendedEvent, ExpandoObject> changeset, Change[] direct) =>
        SinkClaims.Supports(mode) && direct.Length > 0 && !changeset.HasBeenRemoved();

    static async Task<ClaimAcquisition> AcquireClaim(SinkClaimsColumn column, object key, string token)
    {
        switch (await column.Append(key, token))
        {
            case 1:
                return ClaimAcquisition.Locked;
            case 0:
                break;
            default:
                throw new InvalidOperationException("The claim append returned an unexpected row count.");
        }

        var stored = await column.Read(key);
        if (!stored.Exists)
        {
            return ClaimAcquisition.ExpectingInsert;
        }

        if (stored.Claims?.Contains(token, StringComparison.Ordinal) == true)
        {
            return ClaimAcquisition.AlreadyClaimed;
        }

        // The row appeared (or the token was released) after the append. Try to lock it again.
        throw new ClaimRowAppeared();
    }

    static async Task FinishWithoutClaim(SinkClaimsColumn column, object key, string token, bool expectingInsert)
    {
        if (!expectingInsert)
        {
            await column.Replace([key], [token]);
        }
        else if ((await column.Read(key)).Exists)
        {
            // A join can also have touched a row that was inserted after the first check.
            throw new ClaimRowAppeared();
        }
    }

    static async Task RemoveStaleClaims(SinkClaimsColumn column, object key, string token)
    {
        var row = await column.Read(key);
        if (row.Claims?.Contains(token, StringComparison.Ordinal) != true)
        {
            throw new InvalidOperationException("The read model row did not retain the claim.");
        }

        foreach (var group in SinkClaims.Stale(row.Claims, token).Chunk(16))
        {
            await column.Replace([key], group);
        }
    }

    async Task<DbContextScope<ReadModelDbContext>?> OpenClaimLookup()
    {
        var table = ActiveTableName;
        await EnsureLayoutForRead();
        return await _database.ExistingReadModelTable(_eventStoreName, _namespace, table, _columns, ProvenanceTarget);
    }

    async Task<bool> EnsureClaimsTable(string table)
    {
        if (string.Equals(Volatile.Read(ref _claimsReadyTable), table, StringComparison.Ordinal))
        {
            return true;
        }

        await using var scope = await OpenScope(table, ConnectionPurpose.Schema);
        try
        {
            if (await scope.DbContext.EnsureSinkClaims())
            {
                await EnsureCycleReceiptTable(scope.DbContext);
                Volatile.Write(ref _claimsReadyTable, table);
                return true;
            }
        }
        catch (SchemaNotCurrent) when (SinkCycleReceiptSchema.IsVerify(scope.DbContext))
        {
            // Verify cannot provision the additional schema used by a single-step claimed cycle.
        }

        if (Interlocked.Exchange(ref _claimUnavailableLogged, 1) == 0)
        {
            ClaimUnavailable(_logger, table);
        }

        return false;
    }

    async Task RepairClaimsTable(string table)
    {
        Volatile.Write(ref _claimsReadyTable, null);
        if (!await EnsureClaimsTable(table))
        {
            throw new InvalidOperationException("The claim column is unavailable after the read model table changed.");
        }
    }

    object ClaimKey(ReadModelDbContext context, Key key)
    {
        var column = context.Columns.Single(column => column.IsKey);
        var value = key.Value is ExpandoObject ? GetIdString(key) : key.Value;
        return KeyColumnValues.For(column, value, context.Database.GetDatabaseType())
            ?? throw new InvalidOperationException("A claim requires a read model key.");
    }

    async Task<DirectWriteOutcome> ApplyClaimedCycle(CycleWrite write, Change[] direct, object key, string token)
    {
        var column = new SinkClaimsColumn(write.Scope.DbContext);
        var acquisition = await AcquireClaim(column, key, token);
        if (acquisition == ClaimAcquisition.AlreadyClaimed)
        {
            return DirectWriteOutcome.AlreadyClaimed;
        }

        var expectingInsert = acquisition == ClaimAcquisition.ExpectingInsert;
        var outcome = await ApplyJoinsThenDirectChanges(write, direct, expectingInsert);
        if (outcome != DirectWriteOutcome.Written)
        {
            await FinishWithoutClaim(column, key, token, expectingInsert);
            return outcome;
        }

        if (expectingInsert && await column.Append(key, token) != 1)
        {
            throw new InvalidOperationException("The claimed write could not stamp the inserted row.");
        }

        await RemoveStaleClaims(column, key, token);
        return DirectWriteOutcome.ClaimedWritten;
    }
}
