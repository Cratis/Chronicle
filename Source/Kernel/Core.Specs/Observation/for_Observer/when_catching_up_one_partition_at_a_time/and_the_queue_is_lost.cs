// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_catching_up_one_partition_at_a_time;

/// <summary>
/// The queue that held the events is gone, so nobody tells the observer about them (#7339).
/// </summary>
public class and_the_queue_is_lost : given.an_observer_with_a_step_that_finished_early
{
    async Task Because()
    {
        await RunTheOtherStep();
        await Conclude();
        await LetTheObserverSettle();
    }

    [Fact] void should_deliver_the_event_that_no_step_read_once() => TimesReceived(_undelivered).ShouldEqual(1);
    [Fact] void should_deliver_the_last_event_once() => TimesReceived(_lastEvent).ShouldEqual(1);
}
