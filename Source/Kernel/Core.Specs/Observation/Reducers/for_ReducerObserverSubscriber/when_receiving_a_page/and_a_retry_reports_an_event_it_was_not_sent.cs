// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_receiving_a_page;

[PerFactSpecificationLifecycle]
public class and_a_retry_reports_an_event_it_was_not_sent : given.a_page_subscriber
{
    IReadOnlyDictionary<Key, ReducerSubscriberResult> _pipelineResults;

    void Establish()
    {
        _clientResults["first"] = new(ObserverSubscriberResult.Ok(2UL), new ExpandoObject());
        _firstPipeline.ReducePage(Arg.Any<IReadOnlyList<ReducerContext>>(), Arg.Any<ReducerPageDelegate>(), Arg.Any<bool>()).Returns(async call =>
        {
            var contexts = call.Arg<IReadOnlyList<ReducerContext>>();
            _pipelineResults = await call.Arg<ReducerPageDelegate>()([.. contexts.Select(context => new ReducerPagePartition(context.Key, context.Events, null))]);
            return new ReducerPageOutcome(_pipelineResults, _notifications, _writeFailures);
        });
    }

    [Theory]
    [InlineData(ObservationOrigin.CatchUp, true, ObserverSubscriberState.Failed)]
    [InlineData(ObservationOrigin.Replay, true, ObserverSubscriberState.Failed)]
    [InlineData(ObservationOrigin.Retry, null, ObserverSubscriberState.Failed)]
    [InlineData(ObservationOrigin.CatchUp, null, ObserverSubscriberState.Ok)]
    [InlineData(ObservationOrigin.Replay, null, ObserverSubscriberState.Ok)]
    public async Task should_only_fail_the_impossible_answer_when_retrying_a_failed_partition(ObservationOrigin origin, bool? retriesFailedPartition, ObserverSubscriberState expected)
    {
        _result = await _subscriber.OnNextPartitions(
            Batches,
            new ObserverSubscriberContext(new ConnectedClient { ConnectionId = "connection" }) { Origin = origin, RetriesFailedPartition = retriesFailedPartition });

        (ResultFor("first").State, _pipelineResults[(Key)"first"].ObserverResult.State).ShouldEqual((expected, expected));
        ResultFor("first").LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
        ResultFor("second").State.ShouldEqual(ObserverSubscriberState.Ok);
        ResultFor("second").LastSuccessfulObservation.ShouldEqual((EventSequenceNumber)2UL);
    }
}
