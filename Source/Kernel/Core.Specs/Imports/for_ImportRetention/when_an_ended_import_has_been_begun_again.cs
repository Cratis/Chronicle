// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Storage.Imports;

namespace Cratis.Chronicle.Imports.for_ImportRetention;

/// <summary>
/// The sweep reads every import first. Before it reaches one of them, another silo can remove that import and a client can
/// begin a new one with the same identifier.
/// </summary>
public class when_an_ended_import_has_been_begun_again : given.an_import_retention
{
    ImportId _import;

    async Task Establish()
    {
        _import = await Import(ImportState.Completed, _time.Now);
        await _imports.AddChunk(new StagedImportChunk(_import, 0, 0, 0, [], []));
        _grains[_import].Get().Returns(new ImportRecord(_import, EventSequenceId.Log, OnInvalidEvent.Reject, _time.Now) { State = ImportState.Staging });
    }

    async Task Because() => await _retention.Sweep();

    [Fact] async Task should_keep_the_staging_of_the_new_import() => (await _imports.GetChunkSummaries(_import)).Count().ShouldEqual(1);
}
