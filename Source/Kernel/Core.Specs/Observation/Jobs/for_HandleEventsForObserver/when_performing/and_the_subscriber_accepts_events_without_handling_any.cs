// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing;

public class and_the_subscriber_accepts_events_without_handling_any : given.a_debouncing_job_step
{
    HandleEventsForPartitionResult _progress;

    void Establish()
    {
        _performState.EventObservationState = EventObservationState.None;
        _eventCursor.Current.Returns([CreateEvent(1UL, "module"), CreateEvent(2UL, "feature")]);
        _observerSubscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call => Task.FromResult(ObserverSubscriberResult.Ok(call.Arg<Key>() == (Key)"module" ? 1UL : EventSequenceNumber.Unavailable)));
    }

    async Task Because()
    {
        var result = await _jobStep.InvokePerformStep(_performState);
        result.TryGetResult(out var stepResult).ShouldBeTrue();
        _progress = HandleEventsStepResults.ReadProgress(stepResult, new())!;
    }

    [Fact] void should_persist_the_last_handled_event() => _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)1UL);
    [Fact] void should_return_the_last_handled_event() => _progress.LastHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)1UL);
    [Fact] void should_have_read_past_the_unhandled_event() => _progress.LastScannedEventSequenceNumber.ShouldEqual((EventSequenceNumber)2UL);
    [Fact] void should_not_report_the_unhandled_partition() => _observer.DidNotReceive().ReportHandledEvents((Key)"feature", Arg.Any<IReadOnlyDictionary<EventTypeId, EventCount>>(), Arg.Any<JobStepId>(), Arg.Any<EventSequenceNumber>());
}
