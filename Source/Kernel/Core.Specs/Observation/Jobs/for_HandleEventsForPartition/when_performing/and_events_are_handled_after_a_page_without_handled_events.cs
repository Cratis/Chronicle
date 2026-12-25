// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

public class and_events_are_handled_after_a_page_without_handled_events : given.a_client_without_page_delivery
{
    EventSequenceNumber _checkpointBeforeTheLastPage;

    void Establish()
    {
        _performState.LastSuccessfullyHandledEventSequenceNumber = 10UL;
        _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber = 10UL;
        Deliver(typeof(IReactorObserverSubscriber));
        AppendedEvent[][] pages = [[EventOfSize(20)], [EventOfSize(30)]];
        var page = -1;
        _eventCursor.MoveNext().Returns(_ => Task.FromResult(++page < pages.Length));
        _eventCursor.Current.Returns(_ => pages[page]);
        _answer = (events, call) =>
        {
            if (call == 1) return Task.FromResult(ObserverSubscriberResult.Ok(EventSequenceNumber.Unavailable));
            _checkpointBeforeTheLastPage = _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber;
            return Task.FromResult(ObserverSubscriberResult.Ok(events[^1]));
        };
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_move_on_to_the_next_page() => CallsAsText().ShouldEqual("20|30");
    [Fact] void should_keep_the_stored_checkpoint_until_an_event_is_handled() => _checkpointBeforeTheLastPage.ShouldEqual((EventSequenceNumber)10UL);
    [Fact] void should_move_the_checkpoint_to_the_handled_event() => _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)30UL);
}
