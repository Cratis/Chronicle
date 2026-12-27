// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_with_a_discarded_delivery;

public class and_a_catch_up_that_started_at_it_holds_the_partition : given.an_observer_that_passed_the_discarded_delivery
{
    int _storedBeforeRestart;

    async Task Establish()
    {
        await Discard(5UL);
        _storedBeforeRestart = _stored.Count();
    }

    async Task Because()
    {
        await Restart();
        await _observer.PartitionCaughtUp("Q", 9UL, 9UL);
    }

    [Fact] void should_have_stored_the_discarded_event() => _storedBeforeRestart.ShouldEqual(1);
    [Fact] void should_not_catch_up_once_more() => _catchUps.ShouldBeEmpty();
    [Fact] void should_not_keep_the_event_held_back() => _stored.ShouldBeEmpty();
}
