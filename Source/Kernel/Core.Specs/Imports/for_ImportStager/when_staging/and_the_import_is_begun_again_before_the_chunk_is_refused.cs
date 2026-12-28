// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Imports;

namespace Cratis.Chronicle.Imports.for_ImportStager.when_staging;

public class and_the_import_is_begun_again_before_the_chunk_is_refused : given.a_stager
{
    void Establish() => _import.ChunkStaged(Arg.Any<ImportChunkSummary>()).Returns(
        async _ =>
        {
            await BeginAgain();
            return false;
        });

    async Task Because() => _result = await Stage(0, Event());

    [Fact] void should_ask_for_the_chunk_again() => _result.Error.ShouldContain("Send the chunk again");
}
