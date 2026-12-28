// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Imports.for_Import.when_discarding_if_ended;

public class and_it_is_still_open : given.an_import
{
    bool _removed;

    async Task Establish()
    {
        await Begin();
        await StageChunk(0, 1);
    }

    async Task Because() => _removed = await _grain.DiscardIfEnded();

    [Fact] void should_keep_it() => _removed.ShouldBeFalse();
    [Fact] async Task should_keep_its_staging() => (await _imports.GetChunkSummaries(_key.ImportId)).Count().ShouldEqual(1);
}
