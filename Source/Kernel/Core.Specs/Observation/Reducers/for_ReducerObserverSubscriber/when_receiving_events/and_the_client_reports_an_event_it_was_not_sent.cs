// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_receiving_events;

public class and_the_client_reports_an_event_it_was_not_sent : given.a_dispatching_subscriber
{
    ObserverSubscriberResult _result;

    async Task Because()
    {
        var delivery = _subscriber.OnNext("partition", [AppendedEvent.EmptyWithEventSequenceNumber(42)], _context);
        _completion.SetResult(new(ObserverSubscriberResult.Ok(uint.MaxValue), null));
        _result = await delivery;
    }

    [Fact] void should_keep_the_state() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
    [Fact] void should_report_nothing_as_handled() => _result.LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
}
