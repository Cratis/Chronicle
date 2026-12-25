// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_claims_can_not_be_restored;

/// <summary>
/// The observer-wide catch-up does not leave the partition out, so keeping its hold would only start more jobs for it.
/// </summary>
public class and_a_partition_catches_up_beside_the_observer : given.an_observer_whose_claims_can_not_be_restored
{
    async Task Establish()
    {
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(Result<JobId, StartJobError>.Success(_job));
        await _observer.CatchUp();
        await _observer.RegisterCatchingUpPartitions(_job, null, [_registered]);
    }

    Task Because() => _observer.PartitionCaughtUp(_held, 100UL, 100UL);

    [Fact] void should_release_the_partition() => _stateStorage.State.CatchingUpPartitions.ShouldNotContain(_held);
}
