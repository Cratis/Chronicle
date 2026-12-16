// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Imports;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_resuming_an_interrupted_import_commit;

public class and_an_event_index_overflowed : given.an_event_sequence_with_imports
{
    readonly List<EventToAppendToStorage> _stored = [];
    ImportChunkAppendResult _result;

    void Establish() => _publications.AppendManyWithIdentities(Arg.Any<IEnumerable<EventToAppendToStorage>>()).Returns(async call =>
    {
        var events = call.Arg<IEnumerable<EventToAppendToStorage>>().ToArray();
        _stored.AddRange(events);
        return await _log.AppendManyWithIdentities(events);
    });

    async Task Because()
    {
        var chunk = ImportEvents();
        _result = await _eventSequence.AppendImportChunk(_importId, 0, EventSequenceNumber.First, true, [chunk[0] with { Index = -1 }, chunk[1]]);
    }

    [Fact] void should_not_settle_the_chunk() => _result.Errors.ShouldNotBeEmpty();
    [Fact] void should_append_nothing() => _stored.ShouldBeEmpty();
}
