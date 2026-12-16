// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Imports;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_resuming_an_interrupted_import_commit;

/// <summary>
/// The first attempt stores the first slice of a chunk and stops before the checkpoint. Those events are then redacted,
/// which replaces their causation. The resumed attempt must still recognise them as its own and not append them again.
/// </summary>
public class and_the_stored_events_were_redacted : given.an_event_sequence_with_imports
{
    readonly List<EventToAppendToStorage> _stored = [];
    ImportChunkAppendResult _firstSlice;
    IReadOnlyList<ImportEventToAppend> _chunk;

    async Task Establish()
    {
        _publications.AppendManyWithIdentities(Arg.Any<IEnumerable<EventToAppendToStorage>>()).Returns(async call =>
        {
            var events = call.Arg<IEnumerable<EventToAppendToStorage>>().ToArray();
            _stored.AddRange(events);
            return await _log.AppendManyWithIdentities(events);
        });
        _chunk = ImportEvents();

        await _eventSequence.AppendImportChunk(_importId, 0, EventSequenceNumber.First, true, [_chunk[0], _chunk[1]]);
        foreach (var number in new ulong[] { 0, 1 })
        {
            await _log.Redact(number, "reason", CorrelationId.New(), [], [IdentityId.NotSet], DateTimeOffset.UtcNow);
        }

        _stored.Clear();
        _stateStorage.State.SequenceNumber = 2;
    }

    async Task Because() => _firstSlice = await _eventSequence.AppendImportChunk(_importId, 0, EventSequenceNumber.First, true, [_chunk[0], _chunk[1]]);

    [Fact] void should_not_append_the_redacted_events_again() => _stored.ShouldBeEmpty();
    [Fact] void should_report_them_at_their_original_places() => _firstSlice.Outcomes.Select(_ => _.SequenceNumber.Value).ShouldEqual([0UL, 1UL]);
    [Fact] void should_report_them_as_appended() => _firstSlice.Outcomes.ShouldEachConformTo(_ => _.Kind == ImportEventOutcomeKind.Appended);
}
