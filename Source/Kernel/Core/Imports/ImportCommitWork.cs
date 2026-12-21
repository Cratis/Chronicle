// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Sequences;
using Cratis.Chronicle.Storage.Imports;
using AppendedEvent = Cratis.Chronicle.Concepts.Events.AppendedEvent;

namespace Cratis.Chronicle.Imports;

/// <summary>
/// Represents the work of validating and committing one import, resumable from the import's checkpoint.
/// </summary>
/// <param name="key">The <see cref="ImportKey"/>.</param>
/// <param name="import">The <see cref="IImport"/> holding the import's state and checkpoint.</param>
/// <param name="imports">The <see cref="IImportStorage"/> holding the staged chunks.</param>
/// <param name="getEventSequence">Gets the <see cref="IEventSequence"/> the import targets.</param>
/// <param name="commitChunkSize">How many events go to the event sequence in one call.</param>
/// <param name="maxAttempts">How many times a call that could not settle, or a validation pass that had to start over, is tried before the import fails.</param>
/// <param name="timeProvider">The optional <see cref="TimeProvider"/>.</param>
/// <param name="retryDelay">The optional delay between attempts; grows with each attempt when not given.</param>
public class ImportCommitWork(
    ImportKey key,
    IImport import,
    IImportStorage imports,
    Func<EventSequenceId, IEventSequence> getEventSequence,
    int commitChunkSize,
    int maxAttempts,
    TimeProvider? timeProvider = null,
    Func<int, TimeSpan>? retryDelay = null)
{
    /// <summary>
    /// The highest attempt number the delay between waits for room to validate grows to.
    /// </summary>
    const int MaxWaitStep = 20;

    readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    readonly Func<int, TimeSpan> _retryDelay = retryDelay ?? (attempt => TimeSpan.FromMilliseconds(Math.Min(10_000, 500 * attempt)));
    readonly int _commitChunkSize = Math.Max(1, commitChunkSize);

    enum ValidationPass
    {
        Completed = 0,
        Restart = 1,
        WaitForRoom = 2
    }

    /// <summary>Gets the live authorization check for the original caller, if one was supplied.</summary>
    internal Func<bool>? MayAppend { get; init; }

    /// <summary>
    /// Recovers durable events that must not be sent back through the append path.
    /// </summary>
    internal Func<EventSequenceId, EventSequenceNumber, HashSet<long>, CancellationToken, Task<Dictionary<long, AppendedEvent>>>? Recover { get; init; }

    /// <summary>Gets the optional test pacing hook between checkpointed chunks.</summary>
    internal Func<int, CancellationToken, Task>? AfterChunk { get; init; }

    /// <summary>
    /// Runs the work from wherever the import stands.
    /// </summary>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>; the work resumes from its checkpoint after it.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="ImportNotFound">The import does not exist.</exception>
    /// <exception cref="OperationCanceledException">The work was stopped; the import stays where it was and resumes from its checkpoint.</exception>
    public async Task Run(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var record = await import.Get() ?? throw new ImportNotFound(key.ImportId);
        var sequence = getEventSequence(record.EventSequenceId);

        if (record.State == ImportState.Validating)
        {
            if (record.OnInvalid == OnInvalidEvent.Reject)
            {
                List<ImportRejection> rejections;
                try
                {
                    rejections = await Validate(record, sequence, cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    await import.Fail(ex.Message);
                    return;
                }

                if (rejections.Count > 0)
                {
                    await import.ValidationRejected(rejections);
                    return;
                }
            }

            var tail = await sequence.GetTailSequenceNumber();
            await import.CommitStarted(tail.IsActualValue ? tail.Next() : EventSequenceNumber.First);
            record = await import.Get() ?? throw new ImportNotFound(key.ImportId);
        }

        if (record.State != ImportState.Committing) return;

        try
        {
            if (!await Commit(record, sequence, cancellationToken)) return;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            await import.Fail($"The commit stopped after chunk {(await import.Get())?.LastCommittedChunk}: {ex.Message}. Committed events stay committed.");
            return;
        }

        await import.CommitCompleted();
    }

    static EventSequenceNumber After(EventSequenceNumber searchFrom, IEnumerable<ImportEventOutcome> settled)
    {
        var appended = settled.Where(_ => _.Kind == ImportEventOutcomeKind.Appended).Select(_ => _.SequenceNumber.Value).ToArray();
        if (appended.Length == 0) return searchFrom;
        var next = appended.Max() + 1;
        return next > searchFrom.Value ? new EventSequenceNumber(next) : searchFrom;
    }

    static ImportEventOutcome RecoveredOrRejected(ImportEventToAppend @event, Dictionary<long, AppendedEvent> recovered) =>
        recovered.TryGetValue(@event.Index, out var stored)
            ? new(@event.Index, @event.Event.EventType, ImportEventOutcomeKind.Appended, stored.Context.SequenceNumber, [])
            : new(@event.Index, @event.Event.EventType, ImportEventOutcomeKind.Rejected, EventSequenceNumber.Unavailable, [SystemSequenceAppendRules.Refusal]);

    ImportEventToAppend[] RefusedEvents(ImportRecord record, IReadOnlyList<ImportEventToAppend> slice) =>
        SystemSequenceAppendRules.IsSystem(record.EventSequenceId)
            ? slice.Where(_ => SystemSequenceAppendRules.IsServerOwned(key.EventStore, _.Event.EventType.Id.Value)).ToArray()
            : [];

    async Task<List<ImportRejection>> Validate(ImportRecord record, IEventSequence sequence, CancellationToken cancellationToken)
    {
        try
        {
            var failedPasses = 0;
            var waits = 0;
            Exception? lastError = null;
            while (true)
            {
                var rejections = new List<ImportRejection>();
                var (pass, error) = await ValidatePass(record, sequence, rejections, cancellationToken);
                if (pass == ValidationPass.Completed) return rejections;

                if (pass == ValidationPass.WaitForRoom)
                {
                    // Waiting for other imports to finish validating is not a failure, so it is not counted as an attempt.
                    await Task.Delay(_retryDelay(Math.Min(++waits, MaxWaitStep)), _time, cancellationToken);
                    continue;
                }

                lastError = error ?? lastError;
                if (++failedPasses >= maxAttempts) throw new ImportValidationUnavailable(key.ImportId, lastError);
                await Task.Delay(_retryDelay(failedPasses), _time, cancellationToken);
            }
        }
        finally
        {
            // The claims live in the event sequence's memory; they are released however validation ends.
            await ForgetClaims(sequence);
        }
    }

    async Task<(ValidationPass Pass, Exception? Error)> ValidatePass(
        ImportRecord record,
        IEventSequence sequence,
        List<ImportRejection> rejections,
        CancellationToken cancellationToken)
    {
        var first = true;
        for (var chunkIndex = 0; chunkIndex < record.ExpectedChunks; chunkIndex++)
        {
            foreach (var slice in await Slices(chunkIndex))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var refused = RefusedEvents(record, slice);
                if (refused.Length > 0)
                {
                    rejections.AddRange(refused.Select(_ => new ImportRejection(_.Index, _.Event.EventType, [SystemSequenceAppendRules.Refusal])));
                    continue;
                }

                ImportChunkValidationResult result;
                try
                {
                    result = await sequence.ValidateImportChunk(key.ImportId, first, slice);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // A failed call, such as a timed-out grain call, leaves the claims in an unknown state; start over.
                    return (ValidationPass.Restart, ex);
                }

                if (result.MustWait) return (ValidationPass.WaitForRoom, null);
                if (result.MustRestart) return (ValidationPass.Restart, null);
                first = false;
                rejections.AddRange(result.Rejections);
            }
        }

        return (ValidationPass.Completed, null);
    }

    async Task ForgetClaims(IEventSequence sequence)
    {
        try
        {
            await sequence.EndImportValidation(key.ImportId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The event sequence bounds the imports it keeps claims for, so claims that could not be released are
            // dropped when another import needs the room or the grain deactivates.
        }
    }

    async Task<bool> Commit(ImportRecord record, IEventSequence sequence, CancellationToken cancellationToken)
    {
        // The first chunk after a (re)start may already be partly in the log from an attempt that stopped before its
        // checkpoint; later chunks are only searched for when one of their calls is retried.
        var resuming = true;
        for (var chunkIndex = record.LastCommittedChunk + 1; chunkIndex < record.ExpectedChunks; chunkIndex++)
        {
            // Chunk N is only attempted once chunk N-1 is recorded, so none of its events is below the last recorded
            // range, and a search for events an interrupted call stored starts there, never at the start of the commit.
            // On a fresh chunk none of a slice's events is below what the slices before it were given, so the search
            // moves past them. A resumed chunk may hold events an earlier attempt stored for later slices below what
            // this attempt's first slices were given, so its search stays at the recorded range.
            var searchFrom = record.CommittedFrom is { } from ? new EventSequenceNumber(from) : EventSequenceNumber.First;
            var outcomes = new List<ImportEventOutcome>();
            foreach (var slice in await Slices(chunkIndex))
            {
                var settled = (await CommitGuardedSlice(record, sequence, chunkIndex, searchFrom, resuming, slice, cancellationToken)).ToArray();
                outcomes.AddRange(settled);
                if (!resuming) searchFrom = After(searchFrom, settled);
            }

            resuming = false;
            await import.ChunkCommitted(chunkIndex, outcomes);
            record = await import.Get() ?? throw new ImportNotFound(key.ImportId);

            // An operator failed the import, or its retention ran out; nothing more is committed.
            if (record.State != ImportState.Committing) return false;

            if (AfterChunk is { } afterChunk && chunkIndex + 1 < record.ExpectedChunks)
            {
                await afterChunk(chunkIndex, cancellationToken);
            }
        }

        return true;
    }

    Task<IEnumerable<ImportEventOutcome>> CommitSlice(
        IEventSequence sequence,
        int chunkIndex,
        EventSequenceNumber committedFrom,
        bool mayBeCommitted,
        IReadOnlyList<ImportEventToAppend> slice,
        CancellationToken cancellationToken) =>
        SettleWithRetries<IEnumerable<ImportEventOutcome>>(
            chunkIndex,
            async retrying =>
            {
                // A failed call may have committed already, so the next attempt looks first.
                var result = await sequence.AppendImportChunk(key.ImportId, chunkIndex, committedFrom, mayBeCommitted || retrying, slice);
                return (result.IsSettled, result.Outcomes, result.Errors);
            },
            cancellationToken);

    async Task<IEnumerable<ImportEventOutcome>> CommitGuardedSlice(
        ImportRecord record,
        IEventSequence sequence,
        int chunkIndex,
        EventSequenceNumber searchFrom,
        bool resuming,
        IReadOnlyList<ImportEventToAppend> slice,
        CancellationToken cancellationToken)
    {
        var refused = RefusedEvents(record, slice);
        if (refused.Length == 0)
        {
            return await CommitSlice(sequence, chunkIndex, searchFrom, resuming, slice, cancellationToken);
        }

        var indexes = refused.Select(_ => _.Index).ToHashSet();
        var recovered = resuming ? await RecoverRefusedEvents(chunkIndex, record.EventSequenceId, (searchFrom, indexes), cancellationToken) : [];
        var allowed = slice.Where(_ => !indexes.Contains(_.Index)).ToArray();
        var settled = allowed.Length == 0 ? [] : await CommitSlice(sequence, chunkIndex, searchFrom, resuming, allowed, cancellationToken);
        return settled.Concat(refused.Select(_ => RecoveredOrRejected(_, recovered))).OrderBy(_ => _.Index);
    }

    Task<Dictionary<long, AppendedEvent>> RecoverRefusedEvents(
        int chunkIndex,
        EventSequenceId sequence,
        (EventSequenceNumber From, HashSet<long> Indexes) range,
        CancellationToken cancellationToken)
    {
        var recover = Recover ?? throw new InvalidOperationException("Import recovery is required for the system event sequence.");
        return SettleWithRetries<Dictionary<long, AppendedEvent>>(
            chunkIndex,
            async _ => (true, await recover(sequence, range.From, range.Indexes, cancellationToken), []),
            cancellationToken);
    }

    async Task<T> SettleWithRetries<T>(
        int chunkIndex,
        Func<bool, Task<(bool Settled, T Outcome, IEnumerable<string> Errors)>> settle,
        CancellationToken cancellationToken)
    {
        IEnumerable<string> errors = [];
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Refusal is not a transient append failure. Do not retry, checkpoint, or report a successful append.
            if (MayAppend?.Invoke() is false) throw new UnauthorizedAccessException(StoreEntitlementCommandFilter.Refused);
            try
            {
                var (settled, outcome, failures) = await settle(attempt > 1);
                if (settled)
                {
                    return outcome;
                }

                errors = failures;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                errors = [ex.Message];
            }

            if (attempt < maxAttempts)
            {
                await Task.Delay(_retryDelay(attempt), _time, cancellationToken);
            }
        }

        throw new ImportChunkNotCommitted(key.ImportId, chunkIndex, errors);
    }

    async Task<IReadOnlyList<IReadOnlyList<ImportEventToAppend>>> Slices(int chunkIndex)
    {
        var chunk = await imports.GetChunk(key.ImportId, chunkIndex) ?? throw new ImportChunkMissing(key.ImportId, chunkIndex);
        var events = StagedImportEventConverter.ToEventsToAppend(key.ImportId, chunkIndex, chunk.Events, _time.GetUtcNow());
        return [.. events.Chunk(_commitChunkSize)];
    }
}
