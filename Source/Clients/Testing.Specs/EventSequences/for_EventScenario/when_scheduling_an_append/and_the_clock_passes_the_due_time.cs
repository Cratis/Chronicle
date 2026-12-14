// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Testing.EventSequences.for_EventScenario.when_scheduling_an_append;

public class and_the_clock_passes_the_due_time : Specification, IDisposable
{
    EventScenario _scenario;
    EventSourceId _vessel;
    ScheduleAppendResult _result;
    IImmutableList<AppendedEvent> _beforeDue;
    IImmutableList<AppendedEvent> _afterDue;
    ScheduledAppend _schedule;

    void Establish()
    {
        _scenario = new EventScenario();
        _vessel = EventSourceId.New();
    }

    async Task Because()
    {
        var due = _scenario.Time.Now.AddDays(14);
        _result = await _scenario.EventLog.ScheduleAppend("trial", due, _vessel, new TrialEnded("later"));
        _scenario.Time.Advance(TimeSpan.FromDays(14).Subtract(TimeSpan.FromSeconds(1)));
        _beforeDue = await _scenario.EventSequence.GetFromSequenceNumber(EventSequenceNumber.First, _vessel);
        _scenario.Time.Advance(TimeSpan.FromSeconds(1));
        _afterDue = await _scenario.EventSequence.GetFromSequenceNumber(EventSequenceNumber.First, _vessel);
        _schedule = (await _scenario.EventLog.GetScheduledAppend("trial"))!;
    }

    [Fact] void should_schedule_it() => _result.IsScheduled.ShouldBeTrue();
    [Fact] void should_append_nothing_before_it_is_due() => _beforeDue.ShouldBeEmpty();
    [Fact] void should_append_the_event_when_it_is_due() => _afterDue.Count.ShouldEqual(1);
    [Fact] void should_append_the_scheduled_event() => ((TrialEnded)_afterDue[0].Content).EndedAt.ShouldEqual("later");
    [Fact] void should_say_the_event_occurred_when_it_was_due() => _afterDue[0].Context.Occurred.ShouldEqual(_scenario.Time.Now);
    [Fact] void should_record_it_as_delivered() => _schedule.State.ShouldEqual(ScheduledAppendState.Delivered);
    [Fact] void should_record_the_sequence_number_of_the_event() => _schedule.SequenceNumber.ShouldEqual(_afterDue[0].Context.SequenceNumber);

    public void Dispose() => _scenario.Dispose();
}
