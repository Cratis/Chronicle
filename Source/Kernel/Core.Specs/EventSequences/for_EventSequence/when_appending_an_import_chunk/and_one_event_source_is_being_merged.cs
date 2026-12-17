// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Imports;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_an_import_chunk;

public class and_one_event_source_is_being_merged : given.an_event_sequence_with_imports
{
    async Task Establish() => await _eventSequence.FenceForMerge(Guid.NewGuid(), [_events[1].EventSourceId]);

    async Task Because() => _chunkResult = await AppendChunk();

    [Fact] void should_leave_the_chunk_to_be_retried() => _chunkResult.IsSettled.ShouldBeFalse();
    [Fact] void should_reject_no_event() => _chunkResult.Outcomes.Any(_ => _.Kind == ImportEventOutcomeKind.Rejected).ShouldBeFalse();
}
