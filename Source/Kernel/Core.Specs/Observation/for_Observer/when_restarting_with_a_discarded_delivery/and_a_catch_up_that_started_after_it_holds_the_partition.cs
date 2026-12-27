// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_with_a_discarded_delivery;

/// <summary>
/// The catch-up that holds the partition reads from event 7, and the discard of event 3 is reported while it runs. The activation
/// ends before the catch-up does, so only what was stored tells that event 3 still has to be read (#7336).
/// </summary>
public class and_a_catch_up_that_started_after_it_holds_the_partition : given.an_observer_that_passed_the_discarded_delivery
{
    async Task Establish()
    {
        await Discard(7UL);
        await Discard(3UL);
    }

    async Task Because()
    {
        await Restart();
        await _observer.PartitionCaughtUp("Q", 9UL, 9UL);
    }

    [Fact] void should_catch_up_from_the_discarded_event() => _catchUps.Select(_ => _.FromSequenceNumber.Value).ShouldEqual([3UL]);
}
