// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Testing.EventSequences.for_EventScenario.when_appending_with_schedules;

public class and_the_clock_passes_the_due_time : Specification, IDisposable
{
    EventScenario _scenario;
    EventSourceId _vessel;
    AppendManyResult _result;
    IImmutableList<AppendedEvent> _beforeTheDueTime;
    IImmutableList<AppendedEvent> _afterTheDueTime;

    void Establish()
    {
        _scenario = new EventScenario();
        _vessel = EventSourceId.New();
    }

    async Task Because()
    {
        _result = await _scenario.EventLog.AppendManyWithSchedules(
            [new EventForEventSourceId(_vessel, new TrialEnded("granted"))],
            [new ScheduledEvent("trial", _scenario.Time.Now.AddDays(14), new EventForEventSourceId(_vessel, new TrialEnded("expired")))]);
        _scenario.Time.Advance(TimeSpan.FromDays(13));
        _beforeTheDueTime = await _scenario.EventSequence.GetFromSequenceNumber(EventSequenceNumber.First, _vessel);
        _scenario.Time.Advance(TimeSpan.FromDays(1));
        _afterTheDueTime = await _scenario.EventSequence.GetFromSequenceNumber(EventSequenceNumber.First, _vessel);
    }

    [Fact] void should_be_successful() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_report_the_schedule_as_scheduled() => _result.Schedules.Single().Status.ShouldEqual(ScheduleAppendStatus.Scheduled);
    [Fact] void should_append_only_the_event_before_the_due_time() => _beforeTheDueTime.Select(_ => ((TrialEnded)_.Content).EndedAt).ShouldEqual(["granted"]);
    [Fact] void should_append_the_scheduled_event_when_it_is_due() => _afterTheDueTime.Select(_ => ((TrialEnded)_.Content).EndedAt).ShouldEqual(["granted", "expired"]);

    public void Dispose() => _scenario.Dispose();
}
