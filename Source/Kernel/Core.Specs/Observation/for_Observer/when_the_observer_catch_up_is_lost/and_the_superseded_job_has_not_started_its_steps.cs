// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_the_superseded_job_has_not_started_its_steps : given.a_superseded_catch_up_that_is_still_live
{
    async Task Because()
    {
        await SupersedeTheCatchUp(JobStatus.PreparingSteps);
        await Settle();
    }

    [Fact] void should_not_start_a_catch_up_next_to_it() => PartitionsCaughtUpFromTheWaitingEvent.ShouldBeEmpty();
    [Fact] void should_keep_the_hold() => IsHeld.ShouldBeTrue();
}
