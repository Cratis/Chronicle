// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Storage.Imports;

namespace Cratis.Chronicle.Imports.for_Import.when_a_chunk_is_staged;

public class and_it_was_checked_for_another_sequence : given.an_import
{
    bool _kept;

    async Task Establish()
    {
        await Begin(OnInvalidEvent.Skip);
        await _imports.AddChunk(Chunk());
    }

    async Task Because()
    {
        _kept = await _grain.ChunkStaged(Chunk().ToSummary());
        _result = await _grain.Complete(1, 1);
    }

    [Fact] void should_tell_it_was_not_kept() => _kept.ShouldBeFalse();
    [Fact] void should_not_count_the_chunk_when_completing() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_not_commit_without_the_event() => _startedJobs.ShouldBeEmpty();

    StagedImportChunk Chunk() => new(_key.ImportId, 0, 0, 1, [], [new ImportRejection(0, "event-type", ["Not allowed"])], EventSequenceId.Outbox);
}
