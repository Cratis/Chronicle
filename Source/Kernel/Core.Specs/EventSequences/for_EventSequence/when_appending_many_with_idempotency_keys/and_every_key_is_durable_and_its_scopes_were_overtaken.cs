// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_many_with_idempotency_keys;

public class and_every_key_is_durable_and_its_scopes_were_overtaken : given.an_idempotent_batch
{
    void Establish()
    {
        DurableAt(0, 2);
        DurableAt(1, 3);
        DurableAt(2, 4);
        CheckedScopes();
        _batchScopes.Scopes["guard-only-source"] = new ConcurrencyScope(EventSequenceNumber.First, true, null, null, null, null);
        _eventSequenceStorage.GetTailSequenceNumber(Arg.Any<IEnumerable<EventType>?>(), Arg.Any<EventSourceId?>(), Arg.Any<EventSourceType?>(), Arg.Any<EventStreamId?>(), Arg.Any<EventStreamType?>())
            .Returns(Task.FromResult<EventSequenceNumber>(9));
    }

    async Task Because() => _batchResult = await AppendBatch();

    [Fact] void should_succeed() => _batchResult.IsSuccess.ShouldBeTrue();
    [Fact] void should_report_only_hits() => _batchResult.Outcomes.ShouldEqual([AppendOutcome.AlreadyAppended, AppendOutcome.AlreadyAppended, AppendOutcome.AlreadyAppended]);
    [Fact] async Task should_not_write() => await ShouldNotWrite();
}
