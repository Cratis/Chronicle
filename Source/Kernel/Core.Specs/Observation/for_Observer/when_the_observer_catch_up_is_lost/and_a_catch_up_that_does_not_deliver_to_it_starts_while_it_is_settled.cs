// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_a_catch_up_that_does_not_deliver_to_it_starts_while_it_is_settled : given.a_catch_up_that_starts_while_the_hold_is_settled
{
    async Task Because()
    {
        await SettleWhileACatchUpStarts(() => { });
        await Settle();
    }

    [Fact] void should_not_start_a_catch_up_from_the_outdated_jobs() => _startedInTheFirstPass.ShouldEqual(0);
    [Fact] void should_keep_the_hold_until_it_has_looked_again() => _heldAfterTheFirstPass.ShouldBeTrue();
    [Fact] void should_then_catch_up_from_the_waiting_event() => PartitionsCaughtUpFromTheWaitingEvent.ShouldContainOnly(_waitingPartition);
}
