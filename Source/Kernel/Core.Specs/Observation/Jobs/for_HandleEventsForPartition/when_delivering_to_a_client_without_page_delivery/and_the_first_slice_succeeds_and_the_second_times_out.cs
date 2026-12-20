// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_delivering_to_a_client_without_page_delivery;

public class and_the_first_slice_succeeds_and_the_second_times_out : given.a_client_without_page_delivery
{
    readonly TaskCompletionSource<ObserverSubscriberResult> _neverAnswers = new();
    Catch<JobStepResult> _result;

    void Establish()
    {
        _observersConfig = new Observers { BoundCallsWithoutPageDelivery = true, MaxBytesPerSubscriberCall = 5, SubscriberTimeout = 1 };
        _jobStep.TransientRetryDelay = TimeSpan.Zero;
        _answer = (events, call) => call == 1 ? Task.FromResult(ObserverSubscriberResult.Ok(events[^1])) : _neverAnswers.Task;
        Deliver(typeof(IReactorObserverSubscriber), Enumerable.Range(1, 4).Select(_ => EventOfSize((ulong)_)).ToArray());
    }

    async Task Because() => _result = await _jobStep.InvokePerformStep(_performState);

    void Destroy() => _neverAnswers.TrySetCanceled();

    [Fact] void should_not_send_slices_after_the_one_that_timed_out() => CallsAsText().ShouldEqual("1,2|3,4");

    [Fact]
    void should_report_the_first_slice_as_handled() =>
        _observer.Received(1).ReportHandledEvents(
            Arg.Any<Key>(),
            Arg.Any<IReadOnlyDictionary<EventTypeId, EventCount>>(),
            Arg.Any<JobStepId>(),
            (EventSequenceNumber)2UL);

    [Fact]
    void should_fail_at_the_first_event_of_the_second_slice()
    {
        _result.TryGetResult(out var stepResult).ShouldBeTrue();
        TransientTimeouts.TryGetTransientFailure(stepResult, new System.Text.Json.JsonSerializerOptions(), out var failure).ShouldBeTrue();
        failure.FailedAt.ShouldEqual((EventSequenceNumber)3UL);
    }
}
