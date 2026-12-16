// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Imports;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_resuming_an_interrupted_import_commit;

/// <summary>
/// A redaction stores the request's causation. Redacting event 0 with event 1's import causation must not make the
/// tombstone read as index 1: the tombstone is index 0, so resuming must not append index 0 again.
/// </summary>
public class and_a_redaction_request_causation_points_at_another_event : given.an_event_sequence_with_imports
{
    readonly List<EventToAppendToStorage> _stored = [];
    ImportChunkAppendResult _result;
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
        await _log.Redact(0, "reason", CorrelationId.New(), [ImportCausation(1)], [IdentityId.NotSet], DateTimeOffset.UtcNow);
        _stored.Clear();
        _stateStorage.State.SequenceNumber = 2;
    }

    async Task Because() => _result = await _eventSequence.AppendImportChunk(_importId, 0, EventSequenceNumber.First, true, [_chunk[0]]);

    [Fact] void should_not_append_the_redacted_event_again() => _stored.ShouldBeEmpty();
    [Fact] void should_report_it_at_its_original_place() => _result.Outcomes.Single().SequenceNumber.Value.ShouldEqual(0UL);
}
