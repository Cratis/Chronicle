// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Imports.for_ImportStager.when_staging;

public class and_the_import_is_begun_again_while_reading_a_resend : given.a_stager
{
    async Task Establish()
    {
        await Stage(0, Event());
        _importStorage.GetChunk(_key.ImportId, 0).Returns(_ => ReadChunkBeforeBeginningAgain(), _ => _imports.GetChunk(_key.ImportId, 0));
    }

    async Task Because() => _result = await Stage(0, Event());

    [Fact] void should_not_report_the_chunk_as_already_staged() => _result.AlreadyStaged.ShouldBeFalse();
    [Fact] async Task should_stage_the_chunk_in_the_new_import() => (await _imports.GetChunk(_key.ImportId, 0)).ShouldNotBeNull();
}
