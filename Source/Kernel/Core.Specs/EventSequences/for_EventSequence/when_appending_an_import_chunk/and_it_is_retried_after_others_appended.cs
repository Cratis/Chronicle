// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Imports;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_an_import_chunk;

/// <summary>
/// The first call of a slice stored its events at 0 and 1, and its answer was lost. Others then appended events 2 to 9.
/// The retry searches only the sequence numbers the first call appended in, and stores nothing twice.
/// </summary>
public class and_it_is_retried_after_others_appended : given.an_event_sequence_with_imports
{
    readonly List<(EventSequenceNumber From, EventSequenceNumber To)> _ranges = [];
    int _appends;
    ImportChunkAppendResult _retried;
    IReadOnlyList<ImportEventToAppend> _slice;

    async Task Establish()
    {
        _publications.AppendManyWithIdentities(Arg.Any<IEnumerable<EventToAppendToStorage>>()).Returns(call =>
        {
            _appends++;
            return _log.AppendManyWithIdentities(call.Arg<IEnumerable<EventToAppendToStorage>>().ToArray());
        });
        _slice = [ImportEvents()[0], ImportEvents()[1]];
        await _eventSequence.AppendImportChunk(_importId, 0, EventSequenceNumber.First, false, _slice);

        for (ulong number = 2; number < 10; number++) await AppendOutsideTheImport(number);
        _stateStorage.State.SequenceNumber = 10;

        _eventSequenceStorage.GetRange(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>(), Arg.Any<EventSourceId?>(), Arg.Any<IEnumerable<EventType>?>(), Arg.Any<IEnumerable<Tag>?>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _ranges.Add((call.ArgAt<EventSequenceNumber>(0), call.ArgAt<EventSequenceNumber>(1)));
                return _log.GetRange(call.ArgAt<EventSequenceNumber>(0), call.ArgAt<EventSequenceNumber>(1));
            });
    }

    async Task Because() => _retried = await _eventSequence.AppendImportChunk(_importId, 0, EventSequenceNumber.First, true, _slice);

    [Fact] void should_search_only_what_the_first_call_appended_in() => _ranges.Max(_ => _.To.Value).ShouldBeLessThan(2UL);
    [Fact] void should_report_the_stored_events_at_their_places() => _retried.Outcomes.Select(_ => _.SequenceNumber.Value).ShouldEqual([0UL, 1UL]);
    [Fact] void should_not_append_them_again() => _appends.ShouldEqual(1);

    Task AppendOutsideTheImport(ulong sequenceNumber) => _log.Append(
        sequenceNumber,
        EventSourceType.Default,
        "someone-else",
        EventStreamType.All,
        EventStreamId.Default,
        _eventType,
        CorrelationId.New(),
        [],
        [],
        [],
        DateTimeOffset.UtcNow,
        new Dictionary<EventTypeGeneration, ExpandoObject> { [_eventType.Generation] = new() },
        new Dictionary<EventTypeGeneration, EventHash>());
}
