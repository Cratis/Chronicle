// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Imports;

namespace Cratis.Chronicle.Imports.for_ImportStager.when_staging;

public class and_the_winning_chunk_is_removed_from_an_open_import : given.a_stager
{
    void Establish() => _importStorage.AddChunk(Arg.Any<StagedImportChunk>()).Returns(
        _ => Task.FromResult(StagedChunkAddition.Conflicting),
        call => _imports.AddChunk(call.Arg<StagedImportChunk>()));

    async Task Because() => _result = await Stage(0, Event());

    [Fact] void should_stage_without_error() => _result.Error.ShouldBeNull();
    [Fact] async Task should_stage_the_chunk() => (await _imports.GetChunk(_key.ImportId, 0)).ShouldNotBeNull();
}
