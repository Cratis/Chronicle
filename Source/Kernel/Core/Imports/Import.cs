// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Jobs;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Imports;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Imports;

/// <summary>
/// Represents an implementation of <see cref="IImport"/>.
/// </summary>
/// <param name="state">The <see cref="IPersistentState{TState}"/> holding the import.</param>
/// <param name="grainFactory">The <see cref="IGrainFactory"/> for starting the commit job.</param>
/// <param name="storage">The <see cref="IStorage"/> holding the staged chunks.</param>
/// <param name="options">The <see cref="ChronicleOptions"/>.</param>
/// <param name="logger">The logger.</param>
/// <param name="timeProvider">The optional <see cref="TimeProvider"/>; the system clock when not given.</param>
[GrainType("chronicle-import")]
public class Import(
    [PersistentState(nameof(ImportGrainState), WellKnownGrainStorageProviders.Imports)] IPersistentState<ImportGrainState> state,
    IGrainFactory grainFactory,
    IStorage storage,
    IOptions<ChronicleOptions> options,
    ILogger<Import> logger,
    TimeProvider? timeProvider = null) : Grain, IImport
{
    readonly TimeProvider _time = timeProvider ?? TimeProvider.System;

    ImportKey _key = null!;

    ImportRecord? Record => state.State.Record;

    IImportStorage ImportStorage => storage.GetEventStore(_key.EventStore).GetNamespace(_key.Namespace).Imports;

    /// <inheritdoc/>
    public override Task OnActivateAsync(CancellationToken cancellationToken)
    {
        _key = ImportKey.Parse(this.GetPrimaryKeyString());
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task<ImportOperationResult> Begin(EventSequenceId eventSequenceId, OnInvalidEvent onInvalid)
    {
        if (Record is { } existing)
        {
            return existing.EventSequenceId == eventSequenceId && existing.OnInvalid == onInvalid
                ? new(existing)
                : ImportOperationResult.Refused(existing, $"Import '{_key.ImportId}' already exists for event sequence '{existing.EventSequenceId}' with other options.");
        }

        state.State.Record = new ImportRecord(_key.ImportId, eventSequenceId, onInvalid, _time.GetUtcNow());
        await WriteState();
        logger.ImportBegun(_key.ImportId, eventSequenceId);
        return new(Record);
    }

    /// <inheritdoc/>
    public Task<ImportRecord?> Get() => Task.FromResult(Record);

    /// <inheritdoc/>
    public async Task<ImportOperationResult> EnsureAcceptsChunks()
    {
        if (Record is null) return ImportOperationResult.Refused(null, $"Import '{_key.ImportId}' does not exist.");
        if (await AbandonIfExpired()) return ImportOperationResult.Refused(Record, $"Import '{_key.ImportId}' was abandoned after its staging retention ran out.");

        return Record.State.AcceptsChunks()
            ? new(Record)
            : ImportOperationResult.Refused(Record, $"Import '{_key.ImportId}' is {Record.State} and accepts no more chunks.");
    }

    /// <inheritdoc/>
    public async Task<bool> ChunkStaged(ImportChunkSummary summary)
    {
        if (Record is { } record)
        {
            if (record.State.AcceptsChunks())
            {
                if (!summary.WasCheckedFor(record.EventSequenceId))
                {
                    // Dropped before the import records it, so neither progress nor completion counts it afterwards.
                    await RemoveChunkCheckedForAnotherSequence(summary.ChunkIndex);
                    return false;
                }

                state.State.Record = record with { State = ImportState.Staging, LastActivity = _time.GetUtcNow() };
                await WriteState();
                return true;
            }

            // Completion took its counts from staging, so keep a counted chunk for validation or commit.
            if (record.State is ImportState.Validating or ImportState.Committing && summary.ChunkIndex < record.ExpectedChunks) return true;
        }

        await ImportStorage.RemoveChunk(_key.ImportId, summary.ChunkIndex);
        return false;
    }

    /// <inheritdoc/>
    public async Task RemoveChunkCheckedForAnotherSequence(int chunkIndex)
    {
        if (Record is not { } record || !record.State.AcceptsChunks()) return;

        var chunk = await ImportStorage.GetChunk(_key.ImportId, chunkIndex);
        if (chunk?.WasCheckedFor(record.EventSequenceId) == false) await ImportStorage.RemoveChunk(_key.ImportId, chunkIndex);
    }

    /// <inheritdoc/>
    public Task<ImportOperationResult> Complete(int expectedChunks, long expectedEvents) => Complete(expectedChunks, expectedEvents, null);

    /// <inheritdoc/>
    public Task<ImportOperationResult> Complete(int expectedChunks, long expectedEvents, PrincipalKey? caller) => Complete(expectedChunks, expectedEvents, caller, null);

    /// <inheritdoc/>
    public async Task<ImportOperationResult> Complete(int expectedChunks, long expectedEvents, PrincipalKey? caller, ImportAdmission? admission)
    {
        if (Record is null) return ImportOperationResult.Refused(null, $"Import '{_key.ImportId}' does not exist.");
        if (IsRepeatedCompletion(Record, expectedChunks, expectedEvents)) return new(Record);

        if (await AbandonIfExpired() || !Record.State.AcceptsChunks())
        {
            return ImportOperationResult.Refused(Record, $"Import '{_key.ImportId}' is {Record.State} and cannot be completed.");
        }

        var summaries = (await ImportStorage.GetChunkSummaries(_key.ImportId)).Where(_ => _.ChunkIndex < expectedChunks).ToArray();
        var received = summaries.Sum(_ => (long)_.EventsReceived);
        if (summaries.Length != expectedChunks || received != expectedEvents)
        {
            return await FailBeforeCommit(
                $"The import was completed with {expectedChunks} chunks and {expectedEvents} events, but staging holds {summaries.Length} of those chunks with {received} events. Nothing was committed.",
                expectedChunks,
                expectedEvents);
        }

        var retained = await GetRetainedStagingRejections(summaries);
        var rejectedCount = summaries.Sum(_ => (long)_.EventsRejected);
        state.State.Record = Record with
        {
            ExpectedChunks = expectedChunks,
            ExpectedEvents = expectedEvents,
            EventsStaged = summaries.Sum(_ => (long)_.EventsStaged),
            Rejections = retained,
            RejectedCount = rejectedCount,
            LastActivity = _time.GetUtcNow()
        };

        if (rejectedCount > 0 && Record.OnInvalid == OnInvalidEvent.Reject)
        {
            return await FailBeforeCommit($"{rejectedCount} events of the import are invalid. Nothing was committed.", expectedChunks, expectedEvents);
        }

        state.State.Record = Record with { State = ImportState.Validating };
        await WriteState();

        var started = await grainFactory.GetJobsManager(_key.EventStore, _key.Namespace)
            .Start<IImportEvents, ImportEventsRequest>(new(_key.ImportId) { Caller = caller, Admission = admission });
        if (started.TryGetError(out var error))
        {
            await Fail($"The commit job could not be started: {error}");
            return ImportOperationResult.Refused(Record, Record.FailureReason!);
        }

        logger.ImportCompleting(_key.ImportId, expectedChunks, expectedEvents);
        return new(Record);
    }

    /// <inheritdoc/>
    public async Task<ImportOperationResult> Abandon(string reason)
    {
        if (Record is null) return ImportOperationResult.Refused(null, $"Import '{_key.ImportId}' does not exist.");
        if (Record.State == ImportState.Abandoned) return new(Record);
        if (Record.State is ImportState.Validating or ImportState.Committing)
        {
            return ImportOperationResult.Refused(
                Record,
                $"Import '{_key.ImportId}' is {Record.State}; only an import that is still staging can be abandoned. To give up a commit, stop and remove its commit job: the import then fails, keeping what was committed and discarding its staging.");
        }

        if (!Record.State.AcceptsChunks())
        {
            return ImportOperationResult.Refused(Record, $"Import '{_key.ImportId}' is {Record.State}; only an import that is still staging can be abandoned.");
        }

        state.State.Record = Record with { State = ImportState.Abandoned, FailureReason = reason, LastActivity = _time.GetUtcNow() };
        await WriteState();
        await ImportStorage.RemoveChunks(_key.ImportId);
        logger.ImportAbandoned(_key.ImportId, reason);
        return new(Record);
    }

    /// <inheritdoc/>
    public async Task<bool> AbandonIfExpired()
    {
        if (Record?.State.AcceptsChunks() != true) return false;
        if (_time.GetUtcNow() - Record.LastActivity <= options.Value.Imports.StagingRetention) return false;

        await Abandon($"The import was open for longer than the staging retention of {options.Value.Imports.StagingRetention} without activity.");
        return true;
    }

    /// <inheritdoc/>
    public async Task ValidationRejected(IEnumerable<ImportRejection> rejections)
    {
        if (Record is null || Record.State != ImportState.Validating) return;
        var all = rejections.ToArray();
        state.State.Record = Record.WithRejections(all) with
        {
            State = ImportState.Failed,
            FailureReason = $"{all.Length} events of the import would break a constraint. Nothing was committed.",
            LastActivity = _time.GetUtcNow()
        };
        await WriteState();
        await ImportStorage.RemoveChunks(_key.ImportId);
        logger.ImportFailed(_key.ImportId, Record.FailureReason!);
    }

    /// <inheritdoc/>
    public async Task CommitStarted(EventSequenceNumber committedFrom)
    {
        if (Record is null || Record.State != ImportState.Validating) return;
        state.State.Record = Record with { State = ImportState.Committing, CommitStartedAt = committedFrom.Value, LastActivity = _time.GetUtcNow() };
        await WriteState();
    }

    /// <inheritdoc/>
    public async Task ChunkCommitted(int chunkIndex, IEnumerable<ImportEventOutcome> outcomes)
    {
        // A chunk the commit settled after the import was failed mid-commit is in the log all the same, so it is recorded
        // for the counts and ranges to tell the truth; the state stays as it is.
        var committing = Record?.State == ImportState.Committing ||
            (Record?.State == ImportState.Failed && Record.CommitStartedAt is not null);
        if (Record is null || !committing || chunkIndex <= Record.LastCommittedChunk) return;
        var settled = outcomes.ToArray();
        var appended = settled.Where(_ => _.Kind == ImportEventOutcomeKind.Appended).Select(_ => _.SequenceNumber.Value).ToArray();
        var rejected = settled
            .Where(_ => _.Kind == ImportEventOutcomeKind.Rejected)
            .Select(_ => new ImportRejection(_.Index, _.EventType, _.Reasons))
            .ToArray();
        var ranges = appended.Length == 0
            ? Record.CommittedRanges
            : [.. Record.CommittedRanges, new ImportCommittedRange(chunkIndex, appended.Min(), appended.Max())];

        state.State.Record = Record.WithRejections(rejected) with
        {
            LastCommittedChunk = chunkIndex,
            EventsCommitted = Record.EventsCommitted + appended.Length,
            AlreadyAppended = Record.AlreadyAppended + settled.Count(_ => _.Kind == ImportEventOutcomeKind.AlreadyAppended),
            CommittedRanges = ranges,
            LastActivity = _time.GetUtcNow()
        };
        await WriteState();
    }

    /// <inheritdoc/>
    public async Task CommitCompleted()
    {
        if (Record is null || Record.State != ImportState.Committing) return;
        state.State.Record = Record with { State = ImportState.Completed, LastActivity = _time.GetUtcNow() };
        await WriteState();
        await ImportStorage.RemoveChunks(_key.ImportId);
        logger.ImportCompleted(_key.ImportId, Record.EventsCommitted, Record.AlreadyAppended, Record.RejectedCount);
    }

    /// <inheritdoc/>
    public async Task Fail(string reason)
    {
        if (Record?.State.IsTerminal() != false) return;
        state.State.Record = Record with { State = ImportState.Failed, FailureReason = reason, LastActivity = _time.GetUtcNow() };
        await WriteState();

        // A failed import is never committed again, so its staging, which may hold personal data in plaintext, goes.
        await ImportStorage.RemoveChunks(_key.ImportId);
        logger.ImportFailed(_key.ImportId, reason);
    }

    /// <inheritdoc/>
    public async Task<bool> FailIfStalled()
    {
        if (Record?.State is not (ImportState.Validating or ImportState.Committing)) return false;
        var retention = options.Value.Imports.StagingRetention;
        if (_time.GetUtcNow() - Record.LastActivity <= retention) return false;

        // The clock alone cannot tell a stalled commit from one whose kernel was down: a commit job that is still there,
        // running or stopped, resumes the commit from its checkpoint and owns the import until it ends.
        if (await CommitJobMayResume()) return false;

        await Fail($"The import made no progress for longer than the staging retention of {retention}; its commit job is gone or ended. Committed events stay committed.");
        return true;
    }

    /// <inheritdoc/>
    public async Task<bool> RemoveIfExpired()
    {
        if (Record?.State.IsTerminal() != true) return false;

        // Beginning an import again returns the one that exists. Without the record, an application that repeats an import
        // would append every event without an idempotency key again. From the start of the commit, events may be in the log.
        if (Record.State == ImportState.Completed || Record.CommitStartedAt is not null) return false;
        if (_time.GetUtcNow() - Record.LastActivity <= options.Value.Imports.StagingRetention) return false;

        // Clearing the state removes the record and every chunk left of it; the identifier can then be begun afresh.
        await DeactivateOnFailure(state.ClearStateAsync);
        state.State.Record = null;
        return true;
    }

    /// <inheritdoc/>
    public async Task<bool> DiscardIfEnded()
    {
        if (Record?.State.IsTerminal() != true) return false;
        if (await RemoveIfExpired()) return true;

        // An ended import never needs its staging. A chunk written while it ended is removed here, in the same turn as the
        // check, so no import begun again with this identifier can have staged it.
        await ImportStorage.RemoveChunks(_key.ImportId);
        return false;
    }

    static bool IsRepeatedCompletion(ImportRecord record, int expectedChunks, long expectedEvents) =>
        record.State is ImportState.Validating or ImportState.Committing or ImportState.Completed &&
        record.ExpectedChunks == expectedChunks && record.ExpectedEvents == expectedEvents;

    Task WriteState() => DeactivateOnFailure(state.WriteStateAsync);

    async Task DeactivateOnFailure(Func<Task> persist)
    {
        try
        {
            await persist();
        }
        catch
        {
            // The record was changed before it was stored, so this activation must not answer from it again.
            DeactivateOnIdle();
            throw;
        }
    }

    async Task<bool> CommitJobMayResume()
    {
        var jobs = await storage.GetEventStore(_key.EventStore).GetNamespace(_key.Namespace).Jobs.GetJobs<IImportEvents, JobState>();
        return jobs.Match(
            all => all.Any(job => job.Request is ImportEventsRequest request && request.ImportId == _key.ImportId && !job.Status.HasFinished()),

            // Not knowing is not evidence that the job is gone; the next sweep asks again.
            _ => true,
            _ => true);
    }

    async Task<ImportOperationResult> FailBeforeCommit(string reason, int expectedChunks, long expectedEvents)
    {
        state.State.Record = Record! with
        {
            State = ImportState.Failed,
            FailureReason = reason,
            ExpectedChunks = expectedChunks,
            ExpectedEvents = expectedEvents,
            LastActivity = _time.GetUtcNow()
        };
        await WriteState();
        await ImportStorage.RemoveChunks(_key.ImportId);
        logger.ImportFailed(_key.ImportId, reason);
        return ImportOperationResult.Refused(Record, reason);
    }

    async Task<ImportRejection[]> GetRetainedStagingRejections(ImportChunkSummary[] summaries)
    {
        // The summaries carry the rejection counts; only chunks with rejections are read, and only
        // until the import retains as many rejections as it keeps.
        var stagingRejections = new List<ImportRejection>();
        foreach (var summary in summaries.Where(_ => _.EventsRejected > 0))
        {
            if (stagingRejections.Count >= ImportRecord.MaxRetainedRejections) break;
            var chunk = await ImportStorage.GetChunk(_key.ImportId, summary.ChunkIndex);
            if (chunk is not null) stagingRejections.AddRange(chunk.Rejections);
        }

        return stagingRejections.OrderBy(_ => _.Index).Take(ImportRecord.MaxRetainedRejections).ToArray();
    }
}
