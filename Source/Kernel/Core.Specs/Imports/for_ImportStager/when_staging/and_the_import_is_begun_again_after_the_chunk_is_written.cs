// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Imports;

namespace Cratis.Chronicle.Imports.for_ImportStager.when_staging;

public class and_the_import_is_begun_again_after_the_chunk_is_written : given.a_stager
{
    void Establish() => _import.ChunkStaged(Arg.Any<ImportChunkSummary>()).Returns(
        async _ =>
        {
            await BeginAgain();
            return true;
        },
        _ => Task.FromResult(true));

    async Task Because() => _result = await Stage(0, Event());

    [Fact] void should_stage_without_error() => _result.Error.ShouldBeNull();
    [Fact] async Task should_stage_the_chunk_in_the_new_import() => (await _imports.GetChunk(_key.ImportId, 0)).ShouldNotBeNull();
}
