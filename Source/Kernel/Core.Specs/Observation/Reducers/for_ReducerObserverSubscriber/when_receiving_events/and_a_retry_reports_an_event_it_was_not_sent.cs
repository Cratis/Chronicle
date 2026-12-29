// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_receiving_events;

[PerFactSpecificationLifecycle]
public class and_a_retry_reports_an_event_it_was_not_sent : given.a_dispatching_subscriber
{
    ObserverSubscriberResult _pipelineResult;

    void Establish()
    {
        _firstPipeline.Reduce(Arg.Any<ReducerContext>(), Arg.Any<ReducerDelegate>(), Arg.Any<bool>()).Returns(async call =>
        {
            var result = await call.Arg<ReducerDelegate>()(call.Arg<ReducerContext>().Events, null);
            _pipelineResult = result.ObserverResult;
            return null;
        });
    }

    [Theory]
    [InlineData(ObservationOrigin.CatchUp, true, ObserverSubscriberState.Failed)]
    [InlineData(ObservationOrigin.Replay, true, ObserverSubscriberState.Failed)]
    [InlineData(ObservationOrigin.Retry, null, ObserverSubscriberState.Failed)]
    [InlineData(ObservationOrigin.CatchUp, null, ObserverSubscriberState.Ok)]
    [InlineData(ObservationOrigin.Replay, null, ObserverSubscriberState.Ok)]
    public async Task should_only_fail_deliveries_that_retry_a_failed_partition(ObservationOrigin origin, bool? retriesFailedPartition, ObserverSubscriberState expected)
    {
        var delivery = _subscriber.OnNext(
            "partition",
            [AppendedEvent.EmptyWithEventSequenceNumber(42)],
            _context with { Origin = origin, RetriesFailedPartition = retriesFailedPartition });
        _completion.SetResult(new(ObserverSubscriberResult.Ok(43UL), new ExpandoObject()));
        var result = await delivery;

        (result.State, _pipelineResult.State).ShouldEqual((expected, expected));
        result.LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
    }
}
