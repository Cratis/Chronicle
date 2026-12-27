// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.Imports;

namespace Cratis.Chronicle.Imports.for_ImportStager.when_staging;

public class and_the_import_is_begun_again_for_another_event_sequence : given.a_stager
{
    void Establish()
    {
        MakeEventTypePublic();
        _importStorage.AddChunk(Arg.Any<StagedImportChunk>()).Returns(
            async call =>
            {
                await BeginAgain(EventSequenceId.Outbox);
                return await _imports.AddChunk(call.Arg<StagedImportChunk>());
            },
            call => _imports.AddChunk(call.Arg<StagedImportChunk>()));
    }

    async Task Because() => _result = await Stage(0, Event());

    [Fact] void should_stage_without_error() => _result.Error.ShouldBeNull();
    [Fact] async Task should_stage_the_event() => (await _imports.GetChunk(_key.ImportId, 0))!.Events.Count().ShouldEqual(1);
    [Fact] async Task should_not_keep_the_rejection_for_the_earlier_sequence() => (await _imports.GetChunk(_key.ImportId, 0))!.Rejections.ShouldBeEmpty();
}
