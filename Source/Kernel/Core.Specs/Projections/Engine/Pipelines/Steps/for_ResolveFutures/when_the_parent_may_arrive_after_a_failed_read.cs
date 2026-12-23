// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

public class when_the_parent_may_arrive_after_a_failed_read : given.a_reference_waiting_for_its_parent
{
    async Task Because()
    {
        _readFails = true;
        await HandleEventFor("parent-key");
        _readFails = false;
        await HandleEventFor("parent-key", _parentEventType);
    }

    [Fact] void should_read_the_event_again() => _eventReads.ShouldEqual(2);
    [Fact] void should_apply_the_waiting_event() => _applied.ShouldEqual(1);
}
