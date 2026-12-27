// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Storage.Imports;

namespace Cratis.Chronicle.Imports.for_Import.when_discarding_if_ended;

public class and_it_completed_with_staging_left_behind : given.an_import
{
    bool _removed;

    async Task Establish()
    {
        await Begin();
        await StageChunk(0, 1);
        await _grain.Complete(1, 1);
        await _grain.CommitStarted(EventSequenceNumber.First);
        await _grain.CommitCompleted();
        await _imports.AddChunk(new StagedImportChunk(_key.ImportId, 0, 0, 0, [], []));
        _time.Now += TimeSpan.FromHours(25);
    }

    async Task Because() => _removed = await _grain.DiscardIfEnded();

    [Fact] void should_keep_it() => _removed.ShouldBeFalse();
    [Fact] void should_keep_its_record() => Record.State.ShouldEqual(ImportState.Completed);
    [Fact] async Task should_discard_the_staging() => (await _imports.GetChunkSummaries(_key.ImportId)).ShouldBeEmpty();
}
