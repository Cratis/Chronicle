// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.for_Observer.given;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer;

/// <summary>
/// The step of one partition finds no subscriber and stops before event 10, without a failure. The step of another partition handles event 11.
/// </summary>
public class when_catch_up_concludes_after_a_step_stopped_before_reading : an_observer_with_its_jobs
{
    static readonly EventSequenceNumber _skipped = 10UL;
    static readonly EventSequenceNumber _handled = 11UL;
    static readonly JobId _catchUp = JobId.New();
    bool _stoppedWithoutReading;

    void Establish()
    {
        _events.Append(_skipped.Value, partition.Value.ToString()!);
        _events.Append(_handled.Value, other_partition.Value.ToString()!);
        ObserverHasMovedTo(_skipped.Value);
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(_ => Task.FromResult(Result<JobId, StartJobError>.Success(_catchUp)));
    }

    async Task Because()
    {
        await _observer.CatchUp();
        var request = StartedRequests<CatchUpObserverRequest>().Single();
        var job = new JobStateWithLastHandledEvent();

        // The step asks the observer who is subscribed.
        _observer.SetSubscription(ObserverSubscription.Unsubscribed);
        var stopped = await RunPartitionStep(StepFor(request, partition));
        _observer.SetSubscription(subscription);
        _stoppedWithoutReading = _receivedByHealthyClient.Count == 0 && stopped.TryGetError(out _);
        job.HandleResult(stopped, new System.Text.Json.JsonSerializerOptions());
        job.HandleResult(await RunPartitionStep(StepFor(request, other_partition)), new System.Text.Json.JsonSerializerOptions());
        _jobsManager.ClearReceivedCalls();

        // What the job reports when a step did not complete.
        await _observer.CaughtUp(_catchUp, job.LastHandledEventSequenceNumber, EventSequenceNumber.Unavailable);
        await RunStartedCatchUps();
    }

    static HandleEventsForPartitionArguments StepFor(CatchUpObserverRequest request, Concepts.Keys.Key key) =>
        new(request.ObserverKey, request.ObserverType, key, request.FromEventSequenceNumber, _handled, EventObservationState.None, request.EventTypes);

    [Fact] void should_have_stopped_the_step_before_it_read() => _stoppedWithoutReading.ShouldBeTrue();
    [Fact] void should_have_handled_the_event_of_the_other_partition() => _receivedByHealthyClient.ShouldContain(_handled);
    [Fact] void should_not_have_failed_the_partition() => IsFailed(partition).ShouldBeFalse();
    [Fact] void should_deliver_the_event_the_step_did_not_read() => _receivedByHealthyClient.ShouldContain(_skipped);
}
