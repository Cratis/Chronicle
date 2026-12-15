// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_many_with_idempotency_keys;

public class and_a_written_source_was_read_after_its_durable_event_and_was_overtaken : given.an_idempotent_batch
{
    readonly EventSequenceNumber _readAt = 5;

    void Establish()
    {
        DurableAt(0, 4);
        _batchScopes = new(new Dictionary<EventSourceId, ConcurrencyScope>
        {
            [_events[0].EventSourceId] = new ConcurrencyScope(_readAt, true, null, null, null, null)
        });
        _eventSequenceStorage.GetTailSequenceNumber(Arg.Any<IEnumerable<EventType>?>(), Arg.Any<EventSourceId?>(), Arg.Any<EventSourceType?>(), Arg.Any<EventStreamId?>(), Arg.Any<EventStreamType?>())
            .Returns(call => Task.FromResult<EventSequenceNumber>(call.ArgAt<EventSourceId?>(1) == _events[0].EventSourceId ? 7 : EventSequenceNumber.Unavailable));
    }

    async Task Because() => _batchResult = await AppendBatch();

    [Fact] void should_refuse_the_batch() => _batchResult.IsSuccess.ShouldBeFalse();
    [Fact] void should_report_the_durable_source() => _batchResult.Result.ConcurrencyViolations
        .Where(violation => violation.ExpectedSequenceNumber == _readAt).Select(violation => violation.EventSourceId).ShouldContain(_events[0].EventSourceId);
    [Fact] async Task should_not_write() => await ShouldNotWrite();
}
