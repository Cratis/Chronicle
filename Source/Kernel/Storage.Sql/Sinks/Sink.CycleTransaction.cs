// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data;
using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Cratis.Chronicle.Storage.Sql.EventStores.Occurrences;
using Cratis.Chronicle.Storage.Sql.Schema;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <content>
/// The part of <see cref="Sink"/> that runs a multi-write cycle in one database transaction.
/// </content>
/// <remarks>
/// An unledgered cycle with a single write keeps its single command and implicit transaction. A ledgered cycle or a cycle
/// with two or more writes (joins, child removals and the direct change) is rerun as a whole when it fails and nothing else is kept
/// across attempts, so every provider behaves the same: no savepoints, and an aborted PostgreSQL transaction is never
/// reused. Whole-cycle rerun is also how an insert race, a lost guarded compare-and-swap and a missing shadow column
/// are recovered. <see cref="Sink"/> stamps the composite key outside the transaction. Moving it inside is
/// #5427's work. This is partial groundwork for #5427.
/// </remarks>
public partial class Sink
{
    const int MaxInsertRaceReruns = 5;

    enum DirectWriteOutcome
    {
        NoWrite = 0,
        Written = 1,
        Superseded = 2,
        ClaimedWritten = 3,
        AlreadyClaimed = 4
    }

    /// <summary>
    /// Determines whether the changes need two or more writes. Joins and child removals count one step each and every other
    /// change together counts as one direct step. It allocates nothing for the list and array shapes a changeset has.
    /// </summary>
    /// <param name="changes">The changes of the changeset.</param>
    /// <returns>True when the cycle has two or more write steps.</returns>
    internal static bool IsMultiWrite(IEnumerable<Change> changes) =>
        changes is IReadOnlyList<Change> list ? IsMultiWriteList(list) : IsMultiWriteEnumerated(changes);

    static bool IsMultiWriteList(IReadOnlyList<Change> changes)
    {
        var steps = default(WriteStepCount);
        for (var i = 0; i < changes.Count; i++)
        {
            if (steps.AddReachesTwo(changes[i]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Any other shape of changes is not what a changeset has, so this may allocate.
    /// </summary>
    /// <param name="changes">The changes.</param>
    /// <returns>True when the cycle has two or more write steps.</returns>
    static bool IsMultiWriteEnumerated(IEnumerable<Change> changes) =>
        changes.Count(change => change is Joined or ChildRemovedFromAll) + (changes.Any(change => change is not Joined and not ChildRemovedFromAll) ? 1 : 0) >= 2;

    static bool IsVerifyDrift(bool verifying, Exception exception) =>
        verifying && IsMissingReceiptTable(exception);

    async Task<SinkWriteResult> ApplyCycle(CycleWrite write, (Key Partition, EventSequenceNumber Position, ProjectionSinkWriter Writer)? claim = null)
    {
        var nonJoinedChanges = write.Changeset.Changes
            .Where(c => c is not Joined and not ChildRemovedFromAll)
            .ToArray();
        if (write.Changeset.HasBeenRemoved() || nonJoinedChanges.Length > 0)
        {
            EnsureKeyCanBeUsed(write.Scope.DbContext, write.Id);
        }

        var outcome = await RunInCycleTransaction(write.Scope, write.SequenceNumber, nonJoinedChanges.Length > 0, async () =>
        {
            if (claim is not { } position)
            {
                return await ApplyJoinsThenDirectChanges(write, nonJoinedChanges);
            }

            var directOutcome = DirectWriteOutcome.NoWrite;
            var applied = await ExactlyOnceApplication.ApplyOnce(
                new RootJoinPositions(write.Scope.DbContext, position.Writer),
                position.Partition,
                position.Position,
                async () =>
                {
                    if (write.Changeset.HasBeenRemoved())
                    {
                        await RemoveEntry(write.Scope, write.Id);
                    }
                    else
                    {
                        directOutcome = await ApplyJoinsThenDirectChanges(write, nonJoinedChanges);
                    }
                },
                claimBeforeWrite: true);
            return applied ? directOutcome : DirectWriteOutcome.Superseded;
        });

        if (outcome == DirectWriteOutcome.Written)
        {
            await _compositeKeyShadow.Stamp(write.Scope.DbContext, write.Key, write.Id, _logger);
        }

        return outcome == DirectWriteOutcome.Superseded ? SinkWriteResult.Superseded : _appliedWrite;
    }

    async Task<DirectWriteOutcome> ApplyJoinsThenDirectChanges(CycleWrite write, Change[] nonJoinedChanges, bool expectingInsert = false)
    {
        var scope = write.Scope;
        var order = OrderWrites(write.Changeset.Changes);
        await ApplyJoinsAndChildRemovals(scope, order.Leading, write.SequenceNumber, write.Key.ArrayIndexers);
        var outcome = await TryApplyFirstDirectRun(write, nonJoinedChanges, order.FirstDirect, expectingInsert);
        await ApplyTrailingRuns(scope, write.Key, write.Id, write.SequenceNumber, order.Trailing, outcome == DirectWriteOutcome.Written);
        return outcome;
    }

    async Task<DirectWriteOutcome> TryApplyFirstDirectRun(CycleWrite write, Change[] nonJoinedChanges, Change[] firstDirect, bool expectingInsert)
    {
        var scope = write.Scope;
        if (nonJoinedChanges.Length == 0 || !await ShouldWriteDirectChanges(scope, write.Id, write.Changeset, nonJoinedChanges))
        {
            return DirectWriteOutcome.NoWrite;
        }

        var entry = await GetOrAttachEntity(scope, write.Id, write.Key);

        // A claimed write never modifies its own row without first locking it through the append or inserting it itself.
        if (expectingInsert && entry.State != EntityState.Added)
        {
            throw new ClaimRowAppeared();
        }

        if (IsSkippedByWatermark(entry, write.Mode, write.SequenceNumber))
        {
            entry.State = EntityState.Detached;
            return DirectWriteOutcome.Superseded;
        }

        ApplyChangesToEntity(entry, firstDirect, write.Key.ArrayIndexers);
        AdvanceLastHandledSequenceNumber(entry, write.SequenceNumber);
        await SaveRecoveringFromInsertRace(scope, entry, new PendingWrite(write.Id, firstDirect, write.SequenceNumber, write.Key.ArrayIndexers));
        return DirectWriteOutcome.Written;
    }

    Task<DirectWriteOutcome> RunInCycleTransaction(DbContextScope<ReadModelDbContext> scope, EventSequenceNumber sequenceNumber, bool hasDirectChanges, Func<Task<bool>> body) =>
        RunInCycleTransaction(scope, sequenceNumber, hasDirectChanges, async () => await body() ? DirectWriteOutcome.Written : DirectWriteOutcome.NoWrite);

    /// <summary>
    /// Runs the body of a cycle in a transaction together with the cycle's receipt.
    /// </summary>
    /// <param name="scope">The scope holding the context.</param>
    /// <param name="sequenceNumber">The sequence number applied.</param>
    /// <param name="hasDirectChanges">Whether the cycle has a direct change. When an earlier attempt of this call already committed, its direct change counts as written.</param>
    /// <param name="body">The writes. Returns the outcome of the direct change.</param>
    /// <param name="repairClaims">Repairs a missing claim column; present only for claimed cycles.</param>
    /// <returns>The outcome of the direct change.</returns>
    /// <exception cref="InvalidOperationException">Thrown when a claimed write cannot acquire its row, or its receipt has no known outcome.</exception>
    async Task<DirectWriteOutcome> RunInCycleTransaction(DbContextScope<ReadModelDbContext> scope, EventSequenceNumber sequenceNumber, bool hasDirectChanges, Func<Task<DirectWriteOutcome>> body, Func<Task>? repairClaims = null)
    {
        var context = scope.DbContext;
        await EnsureCycleReceiptTable(context);
        var verifying = SinkCycleReceiptSchema.IsVerify(context);

        // The whole cycle is rerun instead of rolling back to a savepoint, which behaves the same on every provider.
        context.Database.AutoSavepointsEnabled = false;
        var strategy = context.Database.CreateExecutionStrategy();

        // A receipt only protects a retry after a lost commit acknowledgment, so a strategy that never retries needs none.
        var state = new CycleAttemptState(Guid.CreateVersion7(), SinkCycleReceipt.ToStored(sequenceNumber.Value), strategy.RetriesOnFailure);
        var insertRaceReruns = 0;
        var claimedReruns = 0;
        var claimsRepaired = false;
        var repaired = false;
        var tableRepaired = false;
        try
        {
            while (true)
            {
                try
                {
                    async Task Operation()
                    {
                        try
                        {
                            await RunCycleAttempt(context, state, body);
                        }
                        catch (Exception exception) when (repairClaims is not null && StorageWriteConflicts.IsTransactionConflict(exception))
                        {
                            throw new SinkClaimTransactionFailed(exception);
                        }
                    }

                    // The receipt probe is the first statement of every retry, inside its transaction.
                    static Task<bool> Verify() => Task.FromResult(false);

                    if (repairClaims is not null && !context.Database.IsSqlite())
                    {
                        // Each statement must see the current committed row. SQLite serializes writers instead.
                        await strategy.ExecuteInTransactionAsync(Operation, Verify, IsolationLevel.ReadCommitted);
                    }
                    else
                    {
                        await strategy.ExecuteInTransactionAsync(Operation, Verify);
                    }

                    return state.DirectOutcome;
                }
                catch (CycleRerun)
                {
                    // The transaction was rolled back; apply the whole cycle again on current state.
                }
                catch (ClaimRowAppeared)
                {
                    if (++claimedReruns > MaxInsertRaceReruns)
                    {
                        throw new InvalidOperationException("The claimed write could not acquire its read model row.");
                    }
                }
                catch (Exception exception) when (repairClaims is not null && StorageWriteConflicts.IsTransactionConflict(exception) && ++claimedReruns <= MaxInsertRaceReruns)
                {
                    // The provider refused the whole transaction (for example a cross-join deadlock).
                }
                catch (DbUpdateException exception) when (IsUniqueViolation(exception) && IsReceiptCollision(exception))
                {
                    // The receipt key is already taken: an earlier attempt of this call committed. Never rerun.
                    // That attempt wrote the direct change, so the idempotent composite-key stamp must still run.
                    if (repairClaims is not null)
                    {
                        return state.CompletedOutcome ?? throw new InvalidOperationException("The claimed write receipt has no known outcome.");
                    }

                    return hasDirectChanges ? DirectWriteOutcome.Written : DirectWriteOutcome.NoWrite;
                }
                catch (DbUpdateException exception) when (IsUniqueViolation(exception) && ++insertRaceReruns <= MaxInsertRaceReruns)
                {
                    // Another writer inserted the row first. Inside a transaction we do not recover in place:
                    // PostgreSQL has aborted it. Rerun, and the row is now found and updated.
                    _telemetry.RecoveredCollision("read-model");
                }
                catch (Exception exception) when (IsVerifyDrift(verifying, exception))
                {
                    // Verify never repairs. Report what is missing, or surface the original error when the receipts are fine.
                    await RejectVerifyDrift(context);
                    throw;
                }
                catch (Exception exception) when (!tableRepaired && IsMissingReceiptTable(exception))
                {
                    // The database lost the table after this sink created it, such as after a restore.
                    tableRepaired = true;
                    Volatile.Write(ref _receiptTableEnsured, 0);
                    await EnsureCycleReceiptTableInMigrate(context);
                }
                catch (Exception exception) when (repairClaims is not null && !claimsRepaired && SinkClaimsColumn.IsMissing(exception))
                {
                    claimsRepaired = true;
                    await repairClaims();
                }
                catch (Exception exception) when (!repaired && ShadowColumns.IsMissingColumn(exception))
                {
                    repaired = true;
                    await context.RepairShadowColumns();
                }
            }
        }
        finally
        {
            await CleanUpReceiptsWhenUsed(context, state);
        }
    }

    Task CleanUpReceiptsWhenUsed(ReadModelDbContext context, CycleAttemptState state) =>
        state.UsesReceipt ? CleanUpReceipts(context, state.ReceiptId) : Task.CompletedTask;

    async Task RunCycleAttempt(ReadModelDbContext context, CycleAttemptState state, Func<Task<DirectWriteOutcome>> body)
    {
        context.ChangeTracker.Clear();
        if (!state.UsesReceipt)
        {
            state.DirectOutcome = await body();
            return;
        }

        await RunReceiptedCycleAttempt(context, state, body);
    }

    async Task RunReceiptedCycleAttempt(ReadModelDbContext context, CycleAttemptState state, Func<Task<DirectWriteOutcome>> body)
    {
        if (state.Attempts++ > 0 && await ProbeReceipt(context, state.ReceiptId, state.StartedAt, state.Sequence))
        {
            // A previous attempt committed and only its acknowledgment was lost.
            state.DirectOutcome = state.CompletedOutcome ?? state.DirectOutcome;
            return;
        }

        state.DirectOutcome = DirectWriteOutcome.NoWrite;

        var receipt = new SinkCycleReceipt(state.ReceiptId, ActiveTableName, state.Sequence, 0);
        context.SinkCycleReceipts.Add(receipt);
        state.DirectOutcome = await body();
        await FlushReceiptIfPending(context, receipt);
        state.StartedAt ??= receipt.CreatedAt;
        state.CompletedOutcome = state.DirectOutcome;
    }

    /// <summary>
    /// Counts the write steps of a changeset. Joins and child removals count one step each and every other change together counts as one.
    /// </summary>
    struct WriteStepCount
    {
        int _steps;
        bool _direct;

        internal bool AddReachesTwo(Change change)
        {
            if (change is Joined or ChildRemovedFromAll)
            {
                _steps++;
            }
            else if (!_direct)
            {
                _direct = true;
                _steps++;
            }

            return _steps >= 2;
        }
    }

    /// <summary>
    /// The inputs of a cycle that needs an explicit transaction.
    /// </summary>
    sealed record CycleWrite
    {
        internal required DbContextScope<ReadModelDbContext> Scope { get; init; }

        internal required Key Key { get; init; }

        internal required string Id { get; init; }

        internal required IChangeset<AppendedEvent, ExpandoObject> Changeset { get; init; }

        internal required EventSequenceNumber SequenceNumber { get; init; }

        internal required SinkWriteMode Mode { get; init; }
    }

    sealed class CycleAttemptState(Guid receiptId, long sequence, bool usesReceipt)
    {
        internal bool UsesReceipt { get; } = usesReceipt;

        internal Guid ReceiptId { get; } = receiptId;

        internal long Sequence { get; } = sequence;

        internal long? StartedAt { get; set; }

        internal int Attempts { get; set; }

        internal DirectWriteOutcome DirectOutcome { get; set; }

        internal DirectWriteOutcome? CompletedOutcome { get; set; }
    }

#pragma warning disable CA1064 // Private control-flow signal that never leaves this class.
    sealed class CycleRerun : Exception;

    sealed class ClaimRowAppeared : Exception;
#pragma warning restore CA1064
}
