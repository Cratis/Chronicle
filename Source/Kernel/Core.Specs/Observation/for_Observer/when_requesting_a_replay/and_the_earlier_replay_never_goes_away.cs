// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay;

public class and_the_earlier_replay_never_goes_away : given.an_unsubscribed_projection
{
    readonly JobId _earlierJob = JobId.New();
    DateTimeOffset _now = DateTimeOffset.UtcNow;

    void Establish()
    {
        _observer.StalledJobsTimeProvider = new Clock(() => _now);
        HasOutstandingJobs(new JobState
        {
            Id = _earlierJob,
            Status = JobStatus.Running,
            Request = new ReplayObserverRequest(_observerKey, ObserverType.Projection, [EventType.Unknown])
        });
        _jobsManager.Delete(_earlierJob).Returns(Task.CompletedTask);
    }

    [Fact]
    async Task should_back_off_removal_but_never_start_beside_the_earlier_job()
    {
        await _observer.RequestReplay();
        await Subscribe();
        await _observer.RunWatchdogAsync();
        _now += TimeSpan.FromSeconds(59);
        await _observer.RunWatchdogAsync();
        await _jobsManager.Received(1).Delete(_earlierJob);

        _now += TimeSpan.FromSeconds(1);
        await _observer.RunWatchdogAsync();
        _now += TimeSpan.FromMinutes(1);
        await _observer.RunWatchdogAsync();
        await _jobsManager.Received(2).Delete(_earlierJob);

        _now += TimeSpan.FromHours(24);
        await _observer.RunWatchdogAsync();
        await _jobsManager.Received(3).Delete(_earlierJob);
        StartedReplays.ShouldEqual(0);
    }

    sealed class Clock(Func<DateTimeOffset> utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow();
    }
}
