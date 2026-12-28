// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Imports;
using Cratis.Monads;
using Microsoft.Extensions.Options;
using Orleans.Concurrency;

namespace Cratis.Chronicle.Imports;

/// <summary>
/// Represents an implementation of <see cref="IImportStager"/>.
/// </summary>
/// <param name="grainFactory">The <see cref="IGrainFactory"/>.</param>
/// <param name="storage">The <see cref="IStorage"/>.</param>
/// <param name="options">The <see cref="ChronicleOptions"/>.</param>
[StatelessWorker]
[GrainType("chronicle-import-stager")]
public class ImportStager(IGrainFactory grainFactory, IStorage storage, IOptions<ChronicleOptions> options) : Grain, IImportStager
{
    const int MaxAttempts = 2;

    /// <inheritdoc/>
    public async Task<ImportChunkStagingResult> Stage(ImportKey key, int chunkIndex, long firstEventIndex, IReadOnlyList<ImportEvent> events, IReadOnlyList<Identity> causedBy)
    {
        if (chunkIndex < 0) return ImportChunkStagingResult.Refused(chunkIndex, "The chunk index must not be negative.");
        if (firstEventIndex < 0) return ImportChunkStagingResult.Refused(chunkIndex, "The index of the first event must not be negative.");

        if (events.Count > 0 && firstEventIndex > long.MaxValue - (events.Count - 1))
            return ImportChunkStagingResult.Refused(chunkIndex, "The chunk's event indexes would exceed the largest index an import can carry.");

        var eventStore = storage.GetEventStore(key.EventStore);
        await NamespaceNameRules.RequireImplicitName(key.Namespace, eventStore);
        var import = grainFactory.GetGrain<IImport>(key);
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var result = await TryStage(key, chunkIndex, firstEventIndex, events, causedBy, eventStore, import);
            if (result.TryGetValue(out var outcome)) return outcome;
        }

        return ImportReplaced(key, chunkIndex);
    }

    static async Task<Option<ImportChunkStagingResult>> ResolveResend(
        IImport import,
        ImportKey key,
        int chunkIndex,
        long firstEventIndex,
        int events,
        ImportRecord? before,
        StagedImportChunk? chunk)
    {
        var after = await import.Get();

        // The storage read must be bracketed by observations of the same import. The second observation also
        // determines whether staging is still open or completion counted this chunk before closing it.
        if (after is not null && after.Created != before?.Created) return Option<ImportChunkStagingResult>.None();
        if (chunk is null)
        {
            // An open import only loses a chunk that was checked for another event sequence, which leaves the index free.
            return after?.State.AcceptsChunks() == true ? Option<ImportChunkStagingResult>.None() : ConflictingChunk(chunkIndex);
        }

        if (after is null || !AcceptsOrCounted(after, chunkIndex))
        {
            return NoMoreChunks(key, chunkIndex, after);
        }

        if (after.State.AcceptsChunks() && !chunk.WasCheckedFor(after.EventSequenceId))
        {
            // The chunk was checked for an earlier import with this identifier; its rejections may not apply to this one.
            await import.RemoveChunkCheckedForAnotherSequence(chunkIndex);
            return Option<ImportChunkStagingResult>.None();
        }

        return AlreadyStaged(chunk, firstEventIndex, events);
    }

    static bool AcceptsOrCounted(ImportRecord record, int chunkIndex) =>
        record.State.AcceptsChunks() ||
        (record.State is ImportState.Validating or ImportState.Committing or ImportState.Completed && chunkIndex < record.ExpectedChunks);

    static ImportChunkStagingResult NoMoreChunks(ImportKey key, int chunkIndex, ImportRecord? record) =>
        ImportChunkStagingResult.Refused(
            chunkIndex,
            record is null ? $"Import '{key.ImportId}' does not exist." : $"Import '{key.ImportId}' is {record.State} and accepts no more chunks.");

    static ImportChunkStagingResult ImportReplaced(ImportKey key, int chunkIndex) =>
        ImportChunkStagingResult.Refused(chunkIndex, $"Import '{key.ImportId}' was begun again while chunk {chunkIndex} was staged. Send the chunk again.");

    static ImportChunkStagingResult AlreadyStaged(StagedImportChunk staged, long firstEventIndex, int events) =>
        staged.ToSummary().Matches(firstEventIndex, events)
            ? ImportChunkStagingResult.From(staged, true)
            : ConflictingChunk(staged.ChunkIndex, staged);

    static ImportChunkStagingResult ConflictingChunk(int chunkIndex, StagedImportChunk? staged = null)
    {
        var error = staged is null
            ? $"Chunk {chunkIndex} was not staged: the chunk that held its index is gone, removed with the import's staging when the import ended."
            : $"Chunk {chunkIndex} is already staged with events {staged.FirstEventIndex} to {staged.FirstEventIndex + staged.EventsReceived - 1}; a chunk with the same index must carry the same events.";
        return ImportChunkStagingResult.Refused(chunkIndex, error);
    }

    async Task<Option<ImportChunkStagingResult>> TryStage(
        ImportKey key,
        int chunkIndex,
        long firstEventIndex,
        IReadOnlyList<ImportEvent> events,
        IReadOnlyList<Identity> causedBy,
        IEventStoreStorage eventStore,
        IImport import)
    {
        var imports = eventStore.GetNamespace(key.Namespace).Imports;
        var accepts = await import.EnsureAcceptsChunks();
        var existing = await imports.GetChunk(key.ImportId, chunkIndex);
        if (existing is not null)
        {
            return await ResolveResend(import, key, chunkIndex, firstEventIndex, events.Count, accepts.Record, existing);
        }

        if (!accepts.IsSuccess) return ImportChunkStagingResult.Refused(chunkIndex, accepts.Error!);

        var prepared = await PrepareChunk(key, chunkIndex, firstEventIndex, events, causedBy, eventStore, accepts.Record!);
        if (!prepared.TryGetResult(out var chunk)) return ImportChunkStagingResult.Refused(chunkIndex, prepared.GetError());

        StagedChunkAddition addition;
        try
        {
            addition = await imports.AddChunk(chunk);
        }
        catch (StagedChunkTooLarge ex)
        {
            return ImportChunkStagingResult.Refused(chunkIndex, ex.Message);
        }

        if (addition != StagedChunkAddition.Added)
        {
            var winner = await imports.GetChunk(key.ImportId, chunkIndex);
            return await ResolveResend(import, key, chunkIndex, firstEventIndex, events.Count, accepts.Record, winner);
        }

        var kept = await import.ChunkStaged(chunk.ToSummary());
        var current = await import.Get();
        if (current is not null && current.Created != accepts.Record!.Created)
        {
            // The new import keeps the chunk, or drops it because it was checked for another event sequence. Both are settled
            // by staging again; any other refusal is for the caller.
            return kept || !chunk.WasCheckedFor(current.EventSequenceId)
                ? Option<ImportChunkStagingResult>.None()
                : ImportReplaced(key, chunkIndex);
        }

        return kept && current is not null && AcceptsOrCounted(current, chunkIndex)
            ? ImportChunkStagingResult.From(chunk, false)
            : NoMoreChunks(key, chunkIndex, current);
    }

    async Task<Result<StagedImportChunk, string>> PrepareChunk(
        ImportKey key,
        int chunkIndex,
        long firstEventIndex,
        IReadOnlyList<ImportEvent> events,
        IReadOnlyList<Identity> causedBy,
        IEventStoreStorage eventStore,
        ImportRecord record)
    {
        if (causedBy.Count != events.Count) return Result<StagedImportChunk, string>.Failed("Every event must have the identity that caused it.");
        var limits = options.Value.Imports;
        if (events.Count > limits.MaxChunkEvents)
            return Result<StagedImportChunk, string>.Failed($"The chunk carries {events.Count} events; the most a chunk may carry is {limits.MaxChunkEvents}.");
        var bytes = events.Sum(ImportEventSize.Of);
        if (bytes > limits.MaxChunkBytes)
            return Result<StagedImportChunk, string>.Failed($"The chunk carries {bytes} bytes of content and metadata; the most a chunk may carry is {limits.MaxChunkBytes}.");

        var staged = new List<StagedImportEvent>();
        var rejections = new List<ImportRejection>();
        for (var position = 0; position < events.Count; position++)
        {
            var (stagedEvent, rejection) = await ImportEventStaging.Stage(
                events[position],
                firstEventIndex + position,
                causedBy[position],
                record.EventSequenceId,
                eventStore.EventTypes,
                eventStore.EventSources);
            if (stagedEvent is not null) staged.Add(stagedEvent);
            if (rejection is not null) rejections.Add(rejection);
        }

        return Result<StagedImportChunk, string>.Success(new StagedImportChunk(key.ImportId, chunkIndex, firstEventIndex, events.Count, staged, rejections, record.EventSequenceId));
    }
}
