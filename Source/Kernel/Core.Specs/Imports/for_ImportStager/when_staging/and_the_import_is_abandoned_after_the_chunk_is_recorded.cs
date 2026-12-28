// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Storage.Imports;

namespace Cratis.Chronicle.Imports.for_ImportStager.when_staging;

public class and_the_import_is_abandoned_after_the_chunk_is_recorded : given.a_stager
{
    void Establish() => _import.ChunkStaged(Arg.Any<ImportChunkSummary>()).Returns(
        async _ =>
        {
            await _imports.Remove(_key.ImportId);
            _record = _record with { State = ImportState.Abandoned };
            return true;
        });

    async Task Because() => _result = await Stage(0, Event());

    [Fact] void should_refuse_the_chunk() => _result.Error.ShouldContain("Abandoned");
}
