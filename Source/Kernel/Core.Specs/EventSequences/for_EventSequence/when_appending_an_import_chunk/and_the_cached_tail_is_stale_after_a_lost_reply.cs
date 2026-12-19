// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Imports;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_an_import_chunk;

/// <summary>
/// The first call of a slice stored its events at 0 and 1, but its reply and the read-back of the tail were lost, so the
/// grain's cached tail still equals where the commit started. The retry still finds the stored events and stores nothing twice.
/// </summary>
public class and_the_cached_tail_is_stale_after_a_lost_reply : given.an_event_sequence_with_imports
{
    readonly List<(EventSequenceNumber From, EventSequenceNumber To)> _ranges = [];
    int _appends;
    ImportChunkAppendResult _retried;
    IReadOnlyList<ImportEventToAppend> _slice;

    async Task Establish()
    {
        _publications.AppendManyWithIdentities(Arg.Any<IEnumerable<EventToAppendToStorage>>()).Returns(async call =>
        {
            _appends++;
            var stored = await _log.AppendManyWithIdentities(call.Arg<IEnumerable<EventToAppendToStorage>>().ToArray());
            if (_appends == 1) throw new InvalidOperationException("The reply was lost.");
            return stored;
        });
        _slice = [ImportEvents()[0], ImportEvents()[1]];
        await _eventSequence.AppendImportChunk(_importId, 0, EventSequenceNumber.First, false, _slice);

        _stateStorage.State.SequenceNumber = EventSequenceNumber.First;

        _eventSequenceStorage.GetRange(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>(), Arg.Any<EventSourceId?>(), Arg.Any<IEnumerable<EventType>?>(), Arg.Any<IEnumerable<Tag>?>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _ranges.Add((call.ArgAt<EventSequenceNumber>(0), call.ArgAt<EventSequenceNumber>(1)));
                return _log.GetRange(call.ArgAt<EventSequenceNumber>(0), call.ArgAt<EventSequenceNumber>(1));
            });
    }

    async Task Because() => _retried = await _eventSequence.AppendImportChunk(_importId, 0, EventSequenceNumber.First, true, _slice);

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
