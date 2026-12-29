// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_watchdog_runs;

public class and_the_failed_replays_cannot_be_read : given.a_replaying_observer_whose_replays_failed
{
    void Establish() => _jobStorage.GetJobs(Arg.Any<JobQuery>())
        .Returns(_ => Task.FromResult(Catch<IImmutableList<JobState>>.Failed(new InvalidOperationException("The job storage is unavailable"))));

    async Task Because() => await _observer.RunWatchdogAsync();

    [Fact] async Task should_replay() => await ShouldHaveStartedReplays(1);
}
