// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reactors;

namespace Cratis.Chronicle.Observation.Reactors.Clients.for_ReactorObserverSubscriber.when_the_client_reports_an_event_it_was_not_sent;

[PerFactSpecificationLifecycle]
public class and_a_page_is_a_retry : given.a_subscriber
{
    void Establish()
    {
        _mediator.When(mediator => mediator.OnNextPage(
            Arg.Any<ReactorId>(),
            Arg.Any<ConnectionId>(),
            Arg.Any<EventStoreName>(),
            Arg.Any<EventStoreNamespaceName>(),
            Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(),
            Arg.Any<IReadOnlyDictionary<Key, TaskCompletionSource<ObserverSubscriberResult>>>(),
            Arg.Any<TimeSpan?>(),
            Arg.Any<ObservationOrigin>(),
            Arg.Any<string?>()))
            .Do(call =>
            {
                var completions = call.Arg<IReadOnlyDictionary<Key, TaskCompletionSource<ObserverSubscriberResult>>>();
                completions[(Key)"first"].SetResult(ObserverSubscriberResult.Ok(2UL));
                completions[(Key)"second"].SetResult(ObserverSubscriberResult.Ok(2UL));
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
        var result = await _subscriber.OnNextPartitions(
            [new((Key)"first", [AppendedEvent.EmptyWithEventSequenceNumber(1)]), new((Key)"second", [AppendedEvent.EmptyWithEventSequenceNumber(2)])],
            _context with { Origin = origin, RetriesFailedPartition = retriesFailedPartition });

        result.Results[(Key)"first"].State.ShouldEqual(expected);
        result.Results[(Key)"first"].LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
        result.Results[(Key)"second"].State.ShouldEqual(ObserverSubscriberState.Ok);
        result.Results[(Key)"second"].LastSuccessfulObservation.ShouldEqual((EventSequenceNumber)2UL);
    }
}
