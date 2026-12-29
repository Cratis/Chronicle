// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.Imports;

namespace Cratis.Chronicle.Imports.for_Import.when_a_chunk_is_staged;

public class and_a_chunk_checked_for_its_sequence_took_the_index : given.an_import
{
    async Task Establish()
    {
        await Begin();
        await _imports.AddChunk(Chunk(EventSequenceId.Log));
    }

    Task Because() => _grain.ChunkStaged(Chunk(EventSequenceId.Outbox).ToSummary());

    [Fact] async Task should_keep_the_chunk_that_took_the_index() => (await _imports.GetChunk(_key.ImportId, 0)).ShouldNotBeNull();

    StagedImportChunk Chunk(EventSequenceId checkedFor) => new(_key.ImportId, 0, 0, 0, [], [], checkedFor);
}
