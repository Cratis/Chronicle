// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Reactors.SideEffects.for_AppendBatchesResultHandler;

public class when_appending_after_a_conditional_batch : given.a_reactor_delivery_with_an_event_log
{
    readonly object _bare = new();
    EventForEventSourceId _targeted;
    EventForEventSourceId[][] _withEmptyBatch;
    EventForEventSourceId[][] _withPopulatedBatch;

    async Task Because()
    {
        _targeted = new EventForEventSourceId(EventSourceId.New(), new object())
        {
            EventStreamType = "Activity",
            EventStreamId = "member-activity",
            EventSourceType = "Member",
            Subject = "member-subject",
            IdempotencyKey = _delivery.IdempotencyKeyFor("targeted")
        };
        var handler = new AppendBatchesResultHandler();
        await handler.Handle(_reactorContext, _eventStore, AppendBatches.Of([], [_bare, _targeted, _bare], [_bare]));
        _withEmptyBatch = Appends();
        _eventLog.ClearReceivedCalls();
        await handler.Handle(_reactorContext, _eventStore, AppendBatches.Of([_bare], [_bare, _targeted, _bare], [_bare]));
        _withPopulatedBatch = Appends();
    }

    [Fact] void should_only_append_nonempty_batches_in_order() =>
        _withEmptyBatch.Select(batch => batch.Length).ShouldEqual([3, 1]);

    [Fact] void should_keep_the_batch_index_when_the_conditional_batch_is_empty() =>
        _withEmptyBatch.SelectMany(batch => batch).Select(@event => @event.IdempotencyKey)
            .ShouldEqual(_withPopulatedBatch.Skip(1).SelectMany(batch => batch).Select(@event => @event.IdempotencyKey));

    [Fact] void should_key_each_bare_event_separately_by_its_batch_and_position()
    {
        var bareKeys = _withPopulatedBatch.SelectMany(batch => batch).Where(@event => @event.Event == _bare)
            .Select(@event => @event.IdempotencyKey).OfType<IdempotencyKey>().Distinct();
        bareKeys.Count().ShouldEqual(4);
    }

    [Fact] void should_route_the_bare_event_to_the_triggering_source() =>
        _withEmptyBatch[0][0].EventSourceId.ShouldEqual(_eventSourceId);

    [Fact] void should_preserve_the_explicit_destination_metadata_and_key() =>
        _withEmptyBatch[0][1].ShouldEqual(_targeted);

    EventForEventSourceId[][] Appends() =>
        _eventLog.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IEventSequence.AppendMany))
            .Select(call => ((IEnumerable<EventForEventSourceId>)call.GetArguments()[0]!).ToArray())
            .ToArray();
}
