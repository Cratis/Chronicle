// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Events.EventSequences;
using Cratis.Chronicle.Storage.Imports;
using InMemoryImportStorage = Cratis.Chronicle.Storage.InMemory.Imports.ImportStorage;

namespace Cratis.Chronicle.Imports.for_ImportCommitWork.when_running;

public class and_the_system_sequence_receives_a_server_owned_type : given.an_import_being_committed
{
    static readonly EventType _kernelType = typeof(EventRevised).GetEventType();

    readonly List<ImportEventOutcome> _outcomes = [];
    readonly Dictionary<long, AppendedEvent> _durable = [];

    async Task Establish()
    {
        var staging = new InMemoryImportStorage();
        for (var chunkIndex = 0; chunkIndex < _record.ExpectedChunks; chunkIndex++)
        {
            var chunk = Chunk(chunkIndex);
            await staging.AddChunk(chunk with { Events = chunk.Events.Select(_ => _ with { EventType = $"{_kernelType.Id.Value}+1" }) });
        }

        _record = _record with { EventSequenceId = "system " };
        _work = new(_key, _import, staging, _ => _sequence, 1000, 3, retryDelay: _ => TimeSpan.Zero)
        {
            Recover = (_, _, indexes, _) => Task.FromResult(_durable.Where(_ => indexes.Contains(_.Key)).ToDictionary())
        };
        _import.When(_ => _.ChunkCommitted(Arg.Any<int>(), Arg.Any<IEnumerable<ImportEventOutcome>>()))
            .Do(call => _outcomes.AddRange(call.Arg<IEnumerable<ImportEventOutcome>>()));
    }

    [Fact]
    async Task should_reject_before_any_append_in_reject_mode()
    {
        await _work.Run(CancellationToken.None);

        await _import.Received(1).ValidationRejected(Arg.Is<IEnumerable<ImportRejection>>(_ => _.Count() == 4));
        await _sequence.DidNotReceiveWithAnyArgs().AppendImportChunk(default!, default, default!, default, default!);
        _record.State.ShouldEqual(ImportState.Failed);
    }

    [Fact]
    async Task should_record_rejections_in_skip_mode_without_appending()
    {
        _record = _record with { OnInvalid = OnInvalidEvent.Skip };

        await _work.Run(CancellationToken.None);

        _outcomes.Count.ShouldEqual(4);
        _outcomes.All(_ => _.Kind == ImportEventOutcomeKind.Rejected).ShouldBeTrue();
        await _sequence.DidNotReceiveWithAnyArgs().AppendImportChunk(default!, default, default!, default, default!);
    }

    [Fact]
    async Task should_checkpoint_a_durable_event_after_an_interruption_without_append()
    {
        _record = _record with { State = ImportState.Committing, CommitStartedAt = 10 };
        var context = EventContext.EmptyWithEventSourceId("source-0") with { EventType = _kernelType, SequenceNumber = 10 };
        _durable[0] = new(context, new ExpandoObject());

        await _work.Run(CancellationToken.None);

        var durable = _outcomes.Single(_ => _.Index == 0);
        durable.Kind.ShouldEqual(ImportEventOutcomeKind.Appended);
        durable.SequenceNumber.Value.ShouldEqual(10UL);
        _outcomes.Where(_ => _.Index != 0).All(_ => _.Kind == ImportEventOutcomeKind.Rejected).ShouldBeTrue();
        await _sequence.DidNotReceiveWithAnyArgs().AppendImportChunk(default!, default, default!, default, default!);
    }
}
