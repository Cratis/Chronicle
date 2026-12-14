// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;

namespace Cratis.Chronicle.Transactions.for_UnitOfWork.when_scheduling;

public class and_the_unit_is_committed : given.a_unit_of_work
{
    static readonly DateTimeOffset _due = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);
    IEnumerable<EventForEventSourceId> _events;
    IEnumerable<ScheduledEvent> _schedules;
    EventSourceId _source;

    void Establish()
    {
        _source = EventSourceId.New();
        _eventSequence.AppendManyWithSchedules(
            Arg.Any<IEnumerable<EventForEventSourceId>>(),
            Arg.Any<IEnumerable<ScheduledEvent>>(),
            Arg.Any<CorrelationId?>(),
            Arg.Any<IEnumerable<string>>(),
            Arg.Any<IEnumerable<KeyValuePair<EventSourceId, ConcurrencyScope>>>())
            .Returns(call =>
            {
                _events = call.Arg<IEnumerable<EventForEventSourceId>>();
                _schedules = call.Arg<IEnumerable<ScheduledEvent>>();
                return new AppendManyResult();
            });
    }

    async Task Because()
    {
        _unitOfWork.AddEvent(EventSequenceId.Log, _source, new Granted(), Auditing.Causation.Unknown());
        _unitOfWork.AddScheduledEvents(EventSequenceId.Log, [new ScheduledEvent("trial", _due, new EventForEventSourceId(_source, new Expired("first")))]);
        _unitOfWork.AddScheduledEvents(EventSequenceId.Log, [new ScheduledEvent("trial", _due.AddDays(1), new EventForEventSourceId(_source, new Expired("second")))]);
        await _unitOfWork.Commit();
    }

    [Fact] void should_append_the_events_with_the_schedules_in_one_call() => _events.Count().ShouldEqual(1);
    [Fact] void should_send_one_schedule_for_the_key() => _schedules.Count().ShouldEqual(1);
    [Fact] void should_keep_the_last_schedule_of_the_key() => ((Expired)_schedules.Single().Event.Event).EndsAt.ShouldEqual("second");
    [Fact] void should_not_use_the_plain_append() => _eventSequence.DidNotReceive().AppendMany(
        Arg.Any<IEnumerable<EventForEventSourceId>>(), Arg.Any<CorrelationId?>(), Arg.Any<IEnumerable<string>>(), Arg.Any<IDictionary<EventSourceId, ConcurrencyScope>>());

    [EventType]
    record Granted;

    [EventType]
    record Expired(string EndsAt);
}
