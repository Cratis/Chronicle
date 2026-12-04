// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.Imports;

namespace Cratis.Chronicle.Imports.for_ImportCommitWork.when_running;

public class and_the_system_sequence_receives_a_server_owned_type : given.an_import_being_committed
{
    void Establish()
    {
        var types = Substitute.For<IEventTypesStorage>();
        types.GetFor(Arg.Any<IEnumerable<EventTypeId>>()).Returns([new EventTypeSchema(new("event-type", 1), EventTypeOwner.Server, EventTypeSource.Code, new JsonSchema())]);
        _work = new(_key, _import, _storage, _ => _sequence, 1000, 3, retryDelay: _ => TimeSpan.Zero) { EventTypes = types };
        _record = _record with { EventSequenceId = EventSequenceId.System };
    }

    [Fact]
    async Task should_reject_the_import_before_any_append_in_reject_mode()
    {
        await _work.Run(CancellationToken.None);
        await _import.Received(1).ValidationRejected(Arg.Is<IEnumerable<ImportRejection>>(_ => _.Count() == 4));
        await _sequence.DidNotReceiveWithAnyArgs().AppendImportChunk(default!, default, default!, default, default!);
        _record.State.ShouldEqual(ImportState.Failed);
    }

    [Theory]
    [InlineData(OnInvalidEvent.Skip, ImportState.Validating)]
    [InlineData(OnInvalidEvent.Skip, ImportState.Committing)]
    public async Task should_record_rejected_events_without_appending_them(OnInvalidEvent onInvalid, ImportState state)
    {
        _record = _record with { OnInvalid = onInvalid, State = state };

        await _work.Run(CancellationToken.None);

        await _sequence.DidNotReceiveWithAnyArgs().AppendImportChunk(default!, default, default!, default, default!);
        await _import.Received(2).ChunkCommitted(Arg.Any<int>(), Arg.Is<IEnumerable<ImportEventOutcome>>(_ => _.All(outcome => outcome.Kind == ImportEventOutcomeKind.Rejected)));
    }
}
