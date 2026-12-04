// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Events.EventSequences;
using Cratis.Chronicle.Storage.Imports;
using InMemoryImportStorage = Cratis.Chronicle.Storage.InMemory.Imports.ImportStorage;

namespace Cratis.Chronicle.Imports.for_ImportCommitWork.when_running;

[PerFactSpecificationLifecycle]
public class and_the_system_sequence_receives_a_server_owned_type : given.an_import_being_committed
{
    static readonly EventType _kernelType = typeof(EventRevised).GetEventType();

    readonly List<ImportEventOutcome> _outcomes = [];
    readonly Dictionary<long, AppendedEvent> _durable = [];
    readonly List<int> _retryAttempts = [];
    int _recoveryCalls;
    bool _failFirstRecovery;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_checkpoint_a_durable_event_without_append_even_if_recovery_needs_a_retry(bool failFirstRecovery)
    {
        _failFirstRecovery = failFirstRecovery;
        _record = _record with { State = ImportState.Committing, CommitStartedAt = 10 };
        var context = EventContext.EmptyWithEventSourceId("source-0") with { EventType = _kernelType, SequenceNumber = 10 };
        _durable[0] = new(context, new ExpandoObject());

        await _work.Run(CancellationToken.None);

        _recoveryCalls.ShouldEqual(failFirstRecovery ? 2 : 1);
        if (failFirstRecovery)
        {
            _retryAttempts.Single().ShouldEqual(1);
        }
        else
        {
            _retryAttempts.ShouldBeEmpty();
        }
        var durable = _outcomes.Single(_ => _.Index == 0);
        durable.Kind.ShouldEqual(ImportEventOutcomeKind.Appended);
        durable.SequenceNumber.Value.ShouldEqual(10UL);
        _outcomes.Where(_ => _.Index != 0).All(_ => _.Kind == ImportEventOutcomeKind.Rejected).ShouldBeTrue();
        await _sequence.DidNotReceiveWithAnyArgs().AppendImportChunk(default!, default, default!, default, default!);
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
        _outcomes.TrueForAll(_ => _.Kind == ImportEventOutcomeKind.Rejected).ShouldBeTrue();
        await _sequence.DidNotReceiveWithAnyArgs().AppendImportChunk(default!, default, default!, default, default!);
    }

    async Task Establish()
    {
        var staging = new InMemoryImportStorage();
        for (var chunkIndex = 0; chunkIndex < _record.ExpectedChunks; chunkIndex++)
        {
            var chunk = Chunk(chunkIndex);
            await staging.AddChunk(chunk with { Events = chunk.Events.Select(_ => _ with { EventType = $"{_kernelType.Id.Value}+1" }) });
        }

        _record = _record with { EventSequenceId = "system " };
        _work = new(_key, _import, staging, _ => _sequence, 1000, 3, retryDelay: RecordRetryDelay)
        {
            Recover = (_, _, indexes, _) => Recover(indexes)
        };
        _import.When(_ => _.ChunkCommitted(Arg.Any<int>(), Arg.Any<IEnumerable<ImportEventOutcome>>()))
            .Do(call => _outcomes.AddRange(call.Arg<IEnumerable<ImportEventOutcome>>()));
    }

    TimeSpan RecordRetryDelay(int attempt)
    {
        _retryAttempts.Add(attempt);
        return TimeSpan.Zero;
    }

    Task<Dictionary<long, AppendedEvent>> Recover(HashSet<long> indexes)
    {
        _recoveryCalls++;
        return _failFirstRecovery && _recoveryCalls == 1
            ? Task.FromException<Dictionary<long, AppendedEvent>>(new TimeoutException())
            : Task.FromResult(_durable.Where(_ => indexes.Contains(_.Key)).ToDictionary());
    }
}
