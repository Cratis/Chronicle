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
    int _removalsAfterSubscribing;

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
        _jobsManager.Stop(_earlierJob).Returns(_ => _removal.Task.ContinueWith(_ => Result.Success<StopJobError>(), TaskScheduler.Default));

        // Any id: configuring it for this job would run the fixture's callback, which takes the job off the list.
        _jobsManager.Delete(Arg.Any<JobId>()).Returns(_removal.Task);
    }

    async Task Because()
    {
        await _observer.RequestReplay();
        await Subscribe().WaitAsync(_bound, TimeProvider.System);
        _removalsAfterSubscribing = Removals;
        await _observer.RunWatchdogAsync().WaitAsync(_bound, TimeProvider.System);
        _now += TimeSpan.FromHours(24);
        await _observer.RunWatchdogAsync().WaitAsync(_bound, TimeProvider.System);
    }

    void Destroy() => _removal.TrySetResult();

    [Fact] void should_not_ask_for_removal_while_subscribing() => _removalsAfterSubscribing.ShouldEqual(0);
    [Fact] void should_not_ask_again_while_the_removal_is_open() => Removals.ShouldEqual(1);
    [Fact] void should_not_start_a_replay() => StartedReplays.ShouldEqual(0);

    sealed class Clock(Func<DateTimeOffset> utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow();
    }
}
