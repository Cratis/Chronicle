// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Reactors.Clients.for_ReactorObserverSubscriber.when_the_client_reports_an_event_it_was_not_sent;

public class and_the_delivery_failed : given.a_subscriber
{
    ObserverSubscriberResult _result;

    async Task Because()
    {
        var delivery = _subscriber.OnNext("partition", [AppendedEvent.EmptyWithEventSequenceNumber(7), AppendedEvent.EmptyWithEventSequenceNumber(8)], _context);
        _completion.SetResult(ObserverSubscriberResult.Failed(uint.MaxValue, "Handler failed"));
        _result = await delivery;
    }

    [Fact] void should_report_the_failure() => _result.State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_report_nothing_as_handled() => _result.LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
    [Fact] void should_keep_the_reason() => _result.ExceptionMessages.ShouldContainOnly("Handler failed");
}
