// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Reactors.Clients.for_ReactorObserverSubscriber;

[PerFactSpecificationLifecycle]
public class when_a_retry_reports_nothing_handled : given.a_subscriber
{
    [Theory]
    [InlineData(ObservationOrigin.CatchUp, true)]
    [InlineData(ObservationOrigin.Replay, true)]
    [InlineData(ObservationOrigin.Retry, null)]
    public async Task should_accept_that_nothing_was_handled(ObservationOrigin origin, bool? retriesFailedPartition)
    {
        var delivery = _subscriber.OnNext(
            "partition",
            [AppendedEvent.EmptyWithEventSequenceNumber(7)],
            _context with { Origin = origin, RetriesFailedPartition = retriesFailedPartition });
        _completion.SetResult(ObserverSubscriberResult.Ok(EventSequenceNumber.Unavailable));

        var result = await delivery;
        result.State.ShouldEqual(ObserverSubscriberState.Ok);
    }
}
