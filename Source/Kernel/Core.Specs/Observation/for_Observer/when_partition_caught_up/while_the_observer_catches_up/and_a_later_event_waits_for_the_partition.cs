// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_caught_up.while_the_observer_catches_up;

public class and_a_later_event_waits_for_the_partition : given.a_partition_with_its_own_catch_up
{
    int _startedBeforeTheConclusion;

    async Task Establish()
    {
        await StartObserverCatchUp();
        _eventsOfThePartition = [_waitingEvent, _nextEvent];
    }

    async Task Because()
    {
        await ReportThePartition();
        _startedBeforeTheConclusion = PartitionCaughtUpFrom.Count();
        await ConcludeObserverCatchUp();
    }

    [Fact] void should_not_catch_up_the_partition_beside_the_observer_catch_up() => _startedBeforeTheConclusion.ShouldEqual(0);
    [Fact] void should_continue_after_what_its_own_catch_up_read() => PartitionCaughtUpFrom.ShouldContainOnly([_waitingEvent.Next()]);
    [Fact] void should_keep_the_partition_held() => IsHeld.ShouldBeTrue();
}
