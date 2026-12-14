// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Testing.EventSequences.for_EventScenario.when_scheduling_an_append;

public class and_the_key_is_scheduled_again : Specification, IDisposable
{
    EventScenario _scenario;
    EventSourceId _vessel;
    ScheduleAppendResult _result;
    IImmutableList<AppendedEvent> _atTheFirstDueTime;
    IImmutableList<AppendedEvent> _atTheSecondDueTime;

    void Establish()
    {
        _scenario = new EventScenario();
        _vessel = EventSourceId.New();
    }

    async Task Because()
    {
        await _scenario.EventLog.ScheduleAppend("trial", _scenario.Time.Now.AddDays(14), _vessel, new TrialEnded("first"));
        _result = await _scenario.EventLog.ScheduleAppend("trial", _scenario.Time.Now.AddDays(30), _vessel, new TrialEnded("second"));
        _scenario.Time.Advance(TimeSpan.FromDays(14));
        _atTheFirstDueTime = await _scenario.EventSequence.GetFromSequenceNumber(EventSequenceNumber.First, _vessel);
        _scenario.Time.Advance(TimeSpan.FromDays(16));
        _atTheSecondDueTime = await _scenario.EventSequence.GetFromSequenceNumber(EventSequenceNumber.First, _vessel);
    }

    [Fact] void should_replace_the_schedule_with_the_next_revision() => _result.Revision.ShouldEqual(2);
    [Fact] void should_not_append_the_replaced_event() => _atTheFirstDueTime.ShouldBeEmpty();
    [Fact] void should_append_the_replacing_event_once() => _atTheSecondDueTime.Count.ShouldEqual(1);
    [Fact] void should_append_the_replacing_event() => ((TrialEnded)_atTheSecondDueTime[0].Content).EndedAt.ShouldEqual("second");

    public void Dispose() => _scenario.Dispose();
}
