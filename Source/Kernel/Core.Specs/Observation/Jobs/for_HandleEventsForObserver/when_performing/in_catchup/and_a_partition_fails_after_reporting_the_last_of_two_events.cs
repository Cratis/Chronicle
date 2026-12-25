// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.in_catchup;

public class and_a_partition_fails_after_reporting_the_last_of_two_events : given.a_performing_job_step
{
    Catch<JobStepResult> _result;

    void Establish()
    {
        _performState.EventObservationState = EventObservationState.Initial;
        _eventCursor.Current.Returns([
            CreateEvent(1UL, "module"),
            CreateEvent(2UL, "module")]);
        _observerSubscriber
            .OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(Task.FromResult(new ObserverSubscriberResult(ObserverSubscriberState.Failed, new(2), ["boom"], "stack")));
    }

    async Task Because() => _result = await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_report_the_failure_at_the_event_the_client_failed_on() => _observer.Received(1).PartitionFailed((Key)"module", new(2), Arg.Any<IEnumerable<string>>(), "stack", FailureKind.Handling);
    [Fact] void should_only_record_the_events_before_the_failed_one_as_handled() => _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual(new EventSequenceNumber(1));
    [Fact] void should_not_report_the_failed_event_as_handled() => _observer.DidNotReceive().ReportHandledEvents(Arg.Any<Key>(), Arg.Any<IReadOnlyDictionary<EventTypeId, EventCount>>(), Arg.Any<JobStepId>(), new(2));
    [Fact] void should_report_the_failure_for_the_partition_with_the_messages_of_the_client() => _observer.Received(1).PartitionFailed((Key)"module", Arg.Any<EventSequenceNumber>(), Arg.Is<IEnumerable<string>>(messages => messages.Single() == "boom"), "stack", FailureKind.Handling);
    [Fact] void should_fail_without_cancelling() => _result.Match(result => result.TryGetError(out var error) && !error.Cancelled, _ => false).ShouldBeTrue();
}
