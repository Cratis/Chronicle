// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay;

public class and_removal_does_not_answer : given.an_unsubscribed_projection
{
    static readonly TimeSpan _bound = TimeSpan.FromSeconds(5);
    readonly JobId _earlierJob = JobId.New();
    readonly TaskCompletionSource _removal = new(TaskCreationOptions.RunContinuationsAsynchronously);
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
        _jobsManager.Stop(_earlierJob).Returns(_ => _removal.Task.ContinueWith(_ => Result.Success<StopJobError>(), TaskScheduler.Default));
        _jobsManager.Delete(_earlierJob).Returns(_removal.Task);
    }

    [Fact]
    async Task should_return_from_subscription_and_the_watchdog_without_waiting_for_removal()
    {
        try
        {
            await _observer.RequestReplay();
            await Subscribe().WaitAsync(_bound);
            await _jobsManager.DidNotReceive().Delete(_earlierJob);
            await _observer.RunWatchdogAsync().WaitAsync(_bound);
            _now += TimeSpan.FromHours(24);
            await _observer.RunWatchdogAsync().WaitAsync(_bound);

            await _jobsManager.Received(1).Delete(_earlierJob);
            StartedReplays.ShouldEqual(0);
        }
        finally
        {
            _removal.TrySetResult();
        }
    }

    sealed class Clock(Func<DateTimeOffset> utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow();
    }
}
