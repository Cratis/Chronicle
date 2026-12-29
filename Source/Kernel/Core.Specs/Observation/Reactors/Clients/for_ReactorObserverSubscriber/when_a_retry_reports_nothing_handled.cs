// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Reactors.Clients.for_ReactorObserverSubscriber;

public class when_a_retry_reports_nothing_handled : given.a_subscriber
{
    ObserverSubscriberResult _result;

    void Establish() => _context = _context with { Origin = ObservationOrigin.Retry };

    async Task Because()
    {
        var delivery = _subscriber.OnNext("partition", [AppendedEvent.EmptyWithEventSequenceNumber(7)], _context);
        _completion.SetResult(ObserverSubscriberResult.Ok(EventSequenceNumber.Unavailable));
        _result = await delivery;
    }

    [Fact] void should_accept_that_nothing_was_handled() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
}
