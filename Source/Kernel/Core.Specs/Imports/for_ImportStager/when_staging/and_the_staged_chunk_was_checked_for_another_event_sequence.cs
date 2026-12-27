// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Imports.for_ImportStager.when_staging;

public class and_the_staged_chunk_was_checked_for_another_event_sequence : given.a_stager
{
    async Task Establish()
    {
        MakeEventTypePublic();
        await Stage(0, Event());
        _record = _record with { EventSequenceId = EventSequenceId.Outbox };
    }

    async Task Because() => _result = await Stage(0, Event());

    [Fact] void should_stage_without_error() => _result.Error.ShouldBeNull();
    [Fact] void should_not_report_the_chunk_as_already_staged() => _result.AlreadyStaged.ShouldBeFalse();
    [Fact] async Task should_stage_the_event() => (await _imports.GetChunk(_key.ImportId, 0))!.Events.Count().ShouldEqual(1);
}
