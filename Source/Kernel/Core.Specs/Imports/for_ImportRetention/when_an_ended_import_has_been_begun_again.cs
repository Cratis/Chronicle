// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Storage.Imports;

namespace Cratis.Chronicle.Imports.for_ImportRetention;

/// <summary>
/// The sweep reads every import first. While it works on one of them, another silo can remove that import and a client can
/// begin a new one with the same identifier, also after the import has answered that it ended.
/// </summary>
public class when_an_ended_import_has_been_begun_again : given.an_import_retention
{
    ImportId _import;

    async Task Establish()
    {
        _import = await Import(ImportState.Failed, LongAgo);
        await _imports.AddChunk(new StagedImportChunk(_import, 0, 0, 0, [], []));
        var ended = await _imports.Get(_import);
        _grains[_import].Get().Returns(async _ =>
        {
            await BeginAgain();
            return ended;
        });
        _grains[_import].DiscardIfEnded().Returns(async _ =>
        {
            await BeginAgain();
            return await (await Activate(_import)).DiscardIfEnded();
        });
    }

    async Task Because() => await _retention.Sweep();

    [Fact] async Task should_keep_only_the_staging_of_the_new_import() => (await _imports.GetChunkSummaries(_import)).Select(_ => _.ChunkIndex).ShouldContainOnly(1);

    async Task BeginAgain()
    {
        await _imports.Remove(_import);
        await _imports.Save(new ImportRecord(_import, EventSequenceId.Log, OnInvalidEvent.Reject, _time.Now) { State = ImportState.Staging });
        await _imports.AddChunk(new StagedImportChunk(_import, 1, 0, 0, [], []));
    }
}
