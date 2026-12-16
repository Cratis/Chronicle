// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_many_with_idempotency_keys;

public class and_some_keys_are_durable_and_a_guard_only_scope_was_overtaken : given.an_idempotent_batch
{
    readonly EventSourceId _guardSource = "guard-only-source";

    void Establish()
    {
        DurableAt(1, 4);
        _batchScopes = new(new Dictionary<EventSourceId, ConcurrencyScope>
        {
            [_guardSource] = new ConcurrencyScope(EventSequenceNumber.First, true, null, null, null, null)
        });
        _eventSequenceStorage.GetTailSequenceNumber(Arg.Any<IEnumerable<EventType>?>(), Arg.Any<EventSourceId?>(), Arg.Any<EventSourceType?>(), Arg.Any<EventStreamId?>(), Arg.Any<EventStreamType?>())
            .Returns(call => Task.FromResult<EventSequenceNumber>(call.ArgAt<EventSourceId?>(1) == _guardSource ? 7 : EventSequenceNumber.Unavailable));
    }

    async Task Because() => _batchResult = await AppendBatch();

    [Fact] void should_refuse_the_batch() => _batchResult.IsSuccess.ShouldBeFalse();
    [Fact] void should_report_the_guard_source() => _batchResult.Result.ConcurrencyViolations.Select(_ => _.EventSourceId).ShouldContain(_guardSource);
    [Fact] async Task should_not_write() => await ShouldNotWrite();
}
