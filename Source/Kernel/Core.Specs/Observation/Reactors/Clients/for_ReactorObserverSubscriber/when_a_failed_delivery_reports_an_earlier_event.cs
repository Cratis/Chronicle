// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Reactors.Clients.for_ReactorObserverSubscriber;

public class when_a_failed_delivery_reports_an_earlier_event : given.a_subscriber
{
    ObserverSubscriberResult _result;

    async Task Because()
    {
        var delivery = _subscriber.OnNext("partition", [AppendedEvent.EmptyWithEventSequenceNumber(7), AppendedEvent.EmptyWithEventSequenceNumber(8)], _context);
        _completion.SetResult(ObserverSubscriberResult.Failed(7UL, "Handler failed"));
        _result = await delivery;
    }

    [Fact] void should_keep_the_reported_event() => _result.LastSuccessfulObservation.ShouldEqual((EventSequenceNumber)7UL);
}
