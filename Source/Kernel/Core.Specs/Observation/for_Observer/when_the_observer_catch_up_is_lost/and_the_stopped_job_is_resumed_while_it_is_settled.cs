// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_the_stopped_job_is_resumed_while_it_is_settled : given.a_catch_up_that_starts_while_the_hold_is_settled
{
    async Task Because()
    {
        await SettleWhileACatchUpStarts(() => ListsTheCatchUp(JobStatus.Running));
        await Settle();
    }

    [Fact] void should_not_start_a_catch_up_next_to_it() => PartitionsCaughtUpFromTheWaitingEvent.ShouldBeEmpty();
    [Fact] void should_keep_the_hold() => IsHeld.ShouldBeTrue();
}
