// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_enqueuing;

public class with_subscriber_that_throws_exception_on_first_handle : given.a_single_subscriber_with_queue_telemetry
{
    AppendedEvent _appendedEvent;
    EventSourceId _eventSourceId;

    void Establish()
    {
        _appendedEvent = AppendedEvent.Empty();
        _eventSourceId = Guid.NewGuid();
        _appendedEvent = _appendedEvent with
        {
            Context = EventContext.Empty with
            {
                EventType = _eventType,
                EventSourceId = _eventSourceId
            }
        };

        _observer
            .When(_ => _.Handle(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>()))
            .Do(_ => throw new Exception());
    }

    async Task Because()
    {
        await _queue.Enqueue([_appendedEvent]);
        await _queue.AwaitQueueDepletion();
    }

    [Fact] void should_not_retry_the_failed_batch() => _observer.Received(1).Handle(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>());
    [Fact] void should_count_suspected_undelivered_events() => _suspectedUndelivered.ShouldEqual(1);
    [Fact] void should_warn_that_the_events_may_not_have_been_delivered() => _recordedLogs.SuspectedUndeliveredWarnings.Count().ShouldEqual(1);
    [Fact] async Task should_remove_the_failed_subscription() => (await _queue.GetSubscriptions()).ShouldBeEmpty();
    [Fact] async Task should_spill_the_observer_to_catch_up_so_the_failed_batch_is_re_read() => await _observer.Received(1).CatchUp();
}
