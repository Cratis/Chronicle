// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_many_with_idempotency_keys;

public class and_a_scope_guards_a_source_the_batch_does_not_write_and_it_was_overtaken : given.an_idempotent_batch
{
    EventSourceId _guardSource = "guard-only-source";

    void Establish()
    {
        _batchScopes = new(new Dictionary<EventSourceId, ConcurrencyScope>
        {
            [_guardSource] = new ConcurrencyScope(EventSequenceNumber.First, true, null, null, null, null)
        });
        _eventSequenceStorage.GetTailSequenceNumber(Arg.Any<IEnumerable<EventType>>(), Arg.Any<EventSourceId?>(), Arg.Any<EventSourceType?>(), Arg.Any<EventStreamId?>(), Arg.Any<EventStreamType?>())
            .Returns(call => Task.FromResult<EventSequenceNumber>(call.ArgAt<EventSourceId?>(1) == _guardSource ? 7 : EventSequenceNumber.Unavailable));
    }

    async Task Because() => _batchResult = await AppendBatch();

    [Fact] void should_refuse_the_batch() => _batchResult.IsSuccess.ShouldBeFalse();
    [Fact] void should_report_a_concurrency_violation() => _batchResult.Result.ConcurrencyViolations.ShouldNotBeEmpty();
    [Fact] void should_write_nothing() => _written.Count.ShouldEqual(0);
}
