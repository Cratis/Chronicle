// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_routing_an_ownerless_catch_up_hold;

public class and_the_jobs_can_not_be_read_while_routing : given.an_observer_with_a_stored_catch_up_hold
{
    async Task Establish()
    {
        // Unavailable from before the activation: a routing that can read the jobs would already have taken the hold over.
        _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(Catch<IImmutableList<JobState>>.Failed(new IOException("The job storage is unavailable")));
        await RestoreStoredHold(_grantPosition);
        await RouteAndSettle();
        _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(Catch<IImmutableList<JobState>>.Success(ImmutableList<JobState>.Empty));
    }

    Task Because() => _observer.CaughtUp(JobId.New(), 150UL);

    [Fact] void should_not_release_the_hold_with_the_observer_catch_up() => _stateStorage.State.CatchingUpPartitions.ShouldContain(_partition);
    [Fact] void should_apply_the_conclusion_of_the_observer_catch_up() => _stateStorage.State.LastHandledEventSequenceNumber.Value.ShouldEqual(150UL);
}
