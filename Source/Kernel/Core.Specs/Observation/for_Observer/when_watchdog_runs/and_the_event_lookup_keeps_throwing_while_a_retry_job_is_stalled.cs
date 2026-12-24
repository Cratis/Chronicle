// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using LookupResult = Cratis.Monads.Result<Cratis.Chronicle.Concepts.Events.EventSequenceNumber, Cratis.Chronicle.EventSequences.GetSequenceNumberError>;

namespace Cratis.Chronicle.Observation.for_Observer.when_watchdog_runs;

public class and_the_event_lookup_keeps_throwing_while_a_retry_job_is_stalled : for_Observer.given.an_observer_with_a_stalled_job
{
    async Task Establish()
    {
        _job.Request = new RetryFailedPartitionRequest(_observerKey, ObserverType.Reactor, "failed", EventSequenceNumber.First, [event_type]);
        _stateStorage.State = _stateStorage.State with { IsReplaying = false, RunningState = ObserverRunningState.Active };
        _failedPartitionsState.Partitions = [new() { Partition = "failed" }];
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>())
            .Returns(_ => Task.FromException<LookupResult>(new TimeoutException()));
        (await Catch.Exception(_observer.TransitionTo<Routing>)).ShouldBeOfExactType<TimeoutException>();
        _jobsManager.ClearReceivedCalls();
    }

    async Task Because()
    {
        await _observer.RunWatchdogAsync();
        AdvanceClock();
        await _observer.RunWatchdogAsync();
    }

    [Fact] async Task should_resume_the_job_once() => await _jobsManager.Received(1).ResumeIfRunning(_job.Id);
    [Fact] async Task should_stay_in_routing() => (await _observer.GetCurrentState()).ShouldBeOfExactType<Routing>();
}
