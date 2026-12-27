// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Diagnostics.Load;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_the_jobs_can_not_be_read_after_the_replay_in_its_place_is_deleted : given.a_reducer_partition_waiting_for_the_observer_catch_up
{
    readonly ManualTimeProvider _clock = new();

    public and_the_jobs_can_not_be_read_after_the_replay_in_its_place_is_deleted() => _timeProvider = _clock;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_keep_the_hold_and_wait_once_the_jobs_can_be_read(bool throws)
    {
        await LoseTheCatchUpAndRestart();
        _jobs.Clear();
        var unavailable = new IOException("The job storage is unavailable");
        _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(_ => throws
            ? Task.FromException<Catch<IImmutableList<JobState>>>(unavailable)
            : Task.FromResult(Catch<IImmutableList<JobState>>.Failed(unavailable)));
        await _observer.RunWatchdogAsync();

        Stored.ReplayingPartitions.ShouldContain(_waitingPartition);
        Failed.ShouldBeEmpty();

        _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(_ => Task.FromResult(Catch<IImmutableList<JobState>>.Success(_jobs.ToImmutableList())));
        await _observer.RunWatchdogAsync();

        Stored.ReplayingPartitions.ShouldContain(_waitingPartition);
        Failed.ShouldBeEmpty();
        _clock.Advance(TimeSpan.FromMinutes(5));
        await _observer.RunWatchdogAsync();

        Stored.ReplayingPartitions.ShouldNotContain(_waitingPartition);
        Failed.Single().ReplayEpoch.ShouldNotBeNull();
    }
}
