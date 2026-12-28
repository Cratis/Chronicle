// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_receiving_events;

public class and_the_client_answers_unknown_with_some_events_handled : given.a_dispatching_subscriber
{
    ObserverSubscriberResult _result;

    async Task Because()
    {
        var delivery = _subscriber.OnNext(
            "partition",
            [
                AppendedEvent.EmptyWithEventSequenceNumber(10UL),
                AppendedEvent.EmptyWithEventSequenceNumber(11UL),
                AppendedEvent.EmptyWithEventSequenceNumber(12UL)
            ],
            _context);
        _completion.SetResult(new(new(ObserverSubscriberState.None, 11UL, [], string.Empty), null));
        _result = await delivery;
    }

    [Fact] void should_keep_the_state() => _result.State.ShouldEqual(ObserverSubscriberState.None);
    [Fact] void should_report_nothing_as_handled() => _result.LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
}
