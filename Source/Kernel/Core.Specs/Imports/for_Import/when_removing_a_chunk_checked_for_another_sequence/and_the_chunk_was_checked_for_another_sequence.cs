// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.Imports;

namespace Cratis.Chronicle.Imports.for_Import.when_removing_a_chunk_checked_for_another_sequence;

public class and_the_chunk_was_checked_for_another_sequence : given.an_import
{
    async Task Establish()
    {
        await Begin();
        await _imports.AddChunk(new StagedImportChunk(_key.ImportId, 0, 0, 0, [], [], EventSequenceId.Outbox));
    }

    Task Because() => _grain.RemoveChunkCheckedForAnotherSequence(0);

    [Fact] async Task should_remove_it() => (await _imports.GetChunk(_key.ImportId, 0)).ShouldBeNull();
}
