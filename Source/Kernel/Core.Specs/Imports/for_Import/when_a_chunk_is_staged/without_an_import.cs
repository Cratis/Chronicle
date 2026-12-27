// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Imports;

namespace Cratis.Chronicle.Imports.for_Import.when_a_chunk_is_staged;

public class without_an_import : given.an_import
{
    bool _kept;

    async Task Establish() => await _imports.AddChunk(new StagedImportChunk(_key.ImportId, 0, 0, 0, [], []));

    async Task Because() => _kept = await _grain.ChunkStaged(new ImportChunkSummary(0, 0, 0, 0, 0));

    [Fact] void should_refuse_it() => _kept.ShouldBeFalse();
    [Fact] async Task should_remove_it_from_staging() => (await _imports.GetChunk(_key.ImportId, 0)).ShouldBeNull();
}
