// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Reactors.Clients.for_ReactorObserverSubscriber.when_the_client_reports_an_event_it_was_not_sent;

public class and_the_delivery_is_a_retry : given.a_subscriber
{
    ObserverSubscriberResult _result;

    void Establish() => _context = _context with { Origin = ObservationOrigin.Retry };

    async Task Because()
    {
        var content = new ExpandoObject();
        ((IDictionary<string, object?>)content)["value"] = "private-content";
        var delivery = _subscriber.OnNext(
            "private-partition",
            [AppendedEvent.EmptyWithEventSequenceNumber(17) with { Content = content }, AppendedEvent.EmptyWithEventSequenceNumber(28)],
            _context);
        _completion.SetResult(ObserverSubscriberResult.Ok(39UL));
        _result = await delivery;
    }

    [Fact] void should_fail_the_delivery() => _result.State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_report_nothing_as_handled() => _result.LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
    [Fact] void should_name_the_reported_position_and_the_delivered_bounds() =>
        new[] { "39", "17", "28" }.All(string.Join(' ', _result.ExceptionMessages).Contains).ShouldBeTrue();
    [Fact] void should_not_expose_the_partition_or_event_content() => string.Join(' ', _result.ExceptionMessages).ShouldNotContain("private-");
}
