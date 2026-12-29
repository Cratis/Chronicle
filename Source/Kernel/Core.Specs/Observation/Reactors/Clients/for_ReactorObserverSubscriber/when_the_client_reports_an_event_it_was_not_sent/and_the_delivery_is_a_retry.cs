// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Reactors.Clients.for_ReactorObserverSubscriber.when_the_client_reports_an_event_it_was_not_sent;

[PerFactSpecificationLifecycle]
public class and_the_delivery_is_a_retry : given.a_subscriber
{
    [Theory]
    [InlineData(ObservationOrigin.CatchUp, true, ObserverSubscriberState.Failed)]
    [InlineData(ObservationOrigin.Replay, true, ObserverSubscriberState.Failed)]
    [InlineData(ObservationOrigin.Retry, null, ObserverSubscriberState.Failed)]
    [InlineData(ObservationOrigin.CatchUp, null, ObserverSubscriberState.Ok)]
    [InlineData(ObservationOrigin.Replay, null, ObserverSubscriberState.Ok)]
    public async Task should_only_fail_deliveries_that_retry_a_failed_partition(ObservationOrigin origin, bool? retriesFailedPartition, ObserverSubscriberState expected)
    {
        var content = new ExpandoObject();
        ((IDictionary<string, object?>)content)["value"] = "private-content";
        var delivery = _subscriber.OnNext(
            "private-partition",
            [AppendedEvent.EmptyWithEventSequenceNumber(17) with { Content = content }, AppendedEvent.EmptyWithEventSequenceNumber(28)],
            _context with { Origin = origin, RetriesFailedPartition = retriesFailedPartition });
        _completion.SetResult(ObserverSubscriberResult.Ok(39UL));
        var result = await delivery;

        result.State.ShouldEqual(expected);
        result.LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
        if (expected == ObserverSubscriberState.Failed)
        {
            var message = string.Join(' ', result.ExceptionMessages);
            new[] { "39", "17", "28" }.All(message.Contains).ShouldBeTrue();
            message.ShouldNotContain("private-");
        }
    }
}
