// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

public class and_the_subscriber_accepts_a_page_without_handling_any_events : given.a_client_without_page_delivery
{
    HandleEventsForPartitionResult _progress;

    void Establish()
    {
        Deliver(typeof(IReactorObserverSubscriber));
        AppendedEvent[][] pages = [[EventOfSize(10)], [EventOfSize(20), EventOfSize(21)]];
        var page = -1;
        _eventCursor.MoveNext().Returns(_ => Task.FromResult(++page < pages.Length));
        _eventCursor.Current.Returns(_ => pages[page]);
        _answer = (events, call) => Task.FromResult(ObserverSubscriberResult.Ok(call == 1 ? events[^1] : EventSequenceNumber.Unavailable));
    }

    async Task Because()
    {
        var result = await _jobStep.InvokePerformStep(_performState);
        result.TryGetResult(out var stepResult).ShouldBeTrue();
        _progress = HandleEventsStepResults.ReadProgress(stepResult, new())!;
    }

    [Fact] void should_deliver_both_pages() => CallsAsText().ShouldEqual("10|20,21");
    [Fact] void should_keep_the_checkpoint_at_the_last_handled_event() => _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)10UL);
    [Fact] void should_return_the_last_handled_event() => _progress.LastHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)10UL);
    [Fact] void should_not_claim_that_every_read_event_was_acknowledged() => _progress.AllReadEventsAcknowledged.ShouldBeFalse();
    [Fact] void should_report_only_the_handled_page() => _observer.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(IObserver.ReportHandledEvents)).ShouldEqual(1);
    [Fact] void should_count_only_the_handled_event() => _observer.Received(1).ReportHandledEvents(Arg.Any<Key>(), Arg.Is<IReadOnlyDictionary<EventTypeId, EventCount>>(counts => counts.Values.Sum(count => (long)count.Value) == 1), Arg.Any<JobStepId>(), new(10));
}
