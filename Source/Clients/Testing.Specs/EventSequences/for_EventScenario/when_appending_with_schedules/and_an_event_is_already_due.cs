// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Testing.EventSequences.for_EventScenario.when_appending_with_schedules;

public class and_an_event_is_already_due : Specification, IDisposable
{
    EventScenario _scenario;
    EventSourceId _vessel;
    IImmutableList<AppendedEvent> _events;

    void Establish()
    {
        _scenario = new EventScenario();
        _vessel = EventSourceId.New();
    }

    async Task Because()
    {
        await _scenario.EventLog.AppendManyWithSchedules(
            [new EventForEventSourceId(_vessel, new TrialEnded("granted"))],
            [new ScheduledEvent("trial", _scenario.Time.Now.AddSeconds(-1), new EventForEventSourceId(_vessel, new TrialEnded("expired")))]);
        _events = await _scenario.EventSequence.GetFromSequenceNumber(EventSequenceNumber.First, _vessel);
    }

    [Fact] void should_append_the_scheduled_event_straight_away() => _events.Select(_ => ((TrialEnded)_.Content).EndedAt).ShouldEqual(["granted", "expired"]);

    public void Dispose() => _scenario.Dispose();
}
