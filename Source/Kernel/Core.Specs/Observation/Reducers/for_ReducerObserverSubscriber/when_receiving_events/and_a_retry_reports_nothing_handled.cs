// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_receiving_events;

public class and_a_retry_reports_nothing_handled : given.a_dispatching_subscriber
{
    ObserverSubscriberResult _result;

    void Establish() => _context = _context with { Origin = ObservationOrigin.Retry };

    async Task Because()
    {
        var delivery = _subscriber.OnNext("partition", [AppendedEvent.EmptyWithEventSequenceNumber(42)], _context);
        _completion.SetResult(new(ObserverSubscriberResult.Ok(EventSequenceNumber.Unavailable), null));
        _result = await delivery;
    }

    [Fact] void should_accept_that_nothing_was_handled() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
}
