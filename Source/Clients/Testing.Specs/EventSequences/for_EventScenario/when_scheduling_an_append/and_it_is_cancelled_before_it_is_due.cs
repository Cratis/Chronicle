// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Testing.EventSequences.for_EventScenario.when_scheduling_an_append;

public class and_it_is_cancelled_before_it_is_due : Specification, IDisposable
{
    EventScenario _scenario;
    EventSourceId _vessel;
    CancelScheduledAppendResult _result;
    IImmutableList<AppendedEvent> _events;

    void Establish()
    {
        _scenario = new EventScenario();
        _vessel = EventSourceId.New();
    }

    async Task Because()
    {
        await _scenario.EventLog.ScheduleAppend("trial", _scenario.Time.Now.AddDays(14), _vessel, new TrialEnded("later"));
        _result = await _scenario.EventLog.CancelScheduledAppend("trial");
        _scenario.Time.Advance(TimeSpan.FromDays(30));
        _events = await _scenario.EventSequence.GetFromSequenceNumber(EventSequenceNumber.First, _vessel);
    }

    [Fact] void should_cancel_it() => _result.IsCancelled.ShouldBeTrue();
    [Fact] void should_never_append_the_event() => _events.ShouldBeEmpty();

    public void Dispose() => _scenario.Dispose();
}
