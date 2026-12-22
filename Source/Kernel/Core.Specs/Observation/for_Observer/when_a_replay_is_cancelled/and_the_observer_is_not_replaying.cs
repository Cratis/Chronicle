// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_replay_is_cancelled;

public class and_the_observer_is_not_replaying : given.an_observer
{
    Task Because() => _observer.ReplayCancelled(null, JobId.New());

    [Fact] void should_not_write_state() => _storageStats.Writes.ShouldEqual(0);
    [Fact] void should_not_start_catchup() => CheckDidNotStartCatchupJob();
}
