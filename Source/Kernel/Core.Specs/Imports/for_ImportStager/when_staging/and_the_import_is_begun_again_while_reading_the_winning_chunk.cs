// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Imports;

namespace Cratis.Chronicle.Imports.for_ImportStager.when_staging;

public class and_the_import_is_begun_again_while_reading_the_winning_chunk : given.a_stager
{
    void Establish()
    {
        _importStorage.GetChunk(_key.ImportId, 0).Returns(
            _ => _imports.GetChunk(_key.ImportId, 0),
            _ => ReadChunkBeforeBeginningAgain(),
            _ => _imports.GetChunk(_key.ImportId, 0));
        _importStorage.AddChunk(Arg.Any<StagedImportChunk>()).Returns(
            async call =>
            {
                var chunk = call.Arg<StagedImportChunk>();
                await _imports.AddChunk(chunk);
                return await _imports.AddChunk(chunk);
            },
            call => _imports.AddChunk(call.Arg<StagedImportChunk>()));
    }

    async Task Because() => _result = await Stage(0, Event());

    [Fact] void should_not_report_the_winner_as_already_staged() => _result.AlreadyStaged.ShouldBeFalse();
    [Fact] async Task should_stage_the_chunk_in_the_new_import() => (await _imports.GetChunk(_key.ImportId, 0)).ShouldNotBeNull();
}
