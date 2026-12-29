// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

public class when_reading_a_waiting_event_fails_on_the_parent_event : given.a_reference_waiting_for_its_parent
{
    int _appliedOnTheParentEvent;

    async Task Because()
    {
        _readFails = true;
        await HandleEventFor("parent-key");
        await HandleEventFor("parent-key", _parentEventType);
        _appliedOnTheParentEvent = _applied;

        _readFails = false;
        await HandleEventFor("parent-key");
    }

    [Fact] void should_not_apply_the_waiting_event_on_the_parent_event() => _appliedOnTheParentEvent.ShouldEqual(0);
    [Fact] void should_apply_the_waiting_event_on_the_next_event() => _applied.ShouldEqual(1);
    [Fact] void should_read_the_event_once_for_each_attempt() => _eventReads.ShouldEqual(3);
}
