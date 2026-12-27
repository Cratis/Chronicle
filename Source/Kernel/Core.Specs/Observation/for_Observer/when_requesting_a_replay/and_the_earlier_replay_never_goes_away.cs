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
    int _removalsBeforeAMinute;
    int _removalsAfterTwoMinutes;

    int Removals => _jobsManager.ReceivedCalls().Count(call =>
        call.GetMethodInfo().Name == nameof(IJobsManager.Delete) && call.GetArguments().OfType<JobId>().Contains(_earlierJob));

    void Establish()
    {
        _observer.StalledJobsTimeProvider = new Clock(() => _now);
        HasOutstandingJobs(new JobState
        {
            Id = _earlierJob,
            Status = JobStatus.Running,
            Request = new ReplayObserverRequest(_observerKey, ObserverType.Projection, [EventType.Unknown])
        });

        // Any id: configuring it for this job would run the fixture's callback, which takes the job off the list.
        _jobsManager.Delete(Arg.Any<JobId>()).Returns(Task.CompletedTask);
    }

    async Task Because()
    {
        await _observer.RequestReplay();
        await Subscribe();
        await _observer.RunWatchdogAsync();
        _now += TimeSpan.FromSeconds(59);
        await _observer.RunWatchdogAsync();
        _removalsBeforeAMinute = Removals;

        _now += TimeSpan.FromSeconds(1);
        await _observer.RunWatchdogAsync();
        _now += TimeSpan.FromMinutes(1);
        await _observer.RunWatchdogAsync();
        _removalsAfterTwoMinutes = Removals;

        _now += TimeSpan.FromHours(24);
        await _observer.RunWatchdogAsync();
    }

    [Fact] void should_ask_for_removal_once_in_the_first_minute() => _removalsBeforeAMinute.ShouldEqual(1);
    [Fact] void should_wait_longer_after_the_second_attempt() => _removalsAfterTwoMinutes.ShouldEqual(2);
    [Fact] void should_keep_asking_for_removal() => Removals.ShouldEqual(3);
    [Fact] void should_never_start_a_replay_beside_the_earlier_one() => StartedReplays.ShouldEqual(0);

    sealed class Clock(Func<DateTimeOffset> utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow();
    }
}
