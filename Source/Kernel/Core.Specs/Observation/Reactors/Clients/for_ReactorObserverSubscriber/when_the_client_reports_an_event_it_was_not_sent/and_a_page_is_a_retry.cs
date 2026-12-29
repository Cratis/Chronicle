// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reactors;

namespace Cratis.Chronicle.Observation.Reactors.Clients.for_ReactorObserverSubscriber.when_the_client_reports_an_event_it_was_not_sent;

public class and_a_page_is_a_retry : given.a_subscriber
{
    ObserverPageResult _result;

    void Establish()
    {
        _context = _context with { Origin = ObservationOrigin.Retry };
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

    async Task Because() => _result = await _subscriber.OnNextPartitions(
        [new((Key)"first", [AppendedEvent.EmptyWithEventSequenceNumber(1)]), new((Key)"second", [AppendedEvent.EmptyWithEventSequenceNumber(2)])], _context);

    [Fact] void should_fail_the_partition_that_reported_an_impossible_position() => _result.Results[(Key)"first"].State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_report_nothing_as_handled_for_that_partition() => _result.Results[(Key)"first"].LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
    [Fact] void should_keep_the_answer_of_the_other_partition() => (_result.Results[(Key)"second"].State, _result.Results[(Key)"second"].LastSuccessfulObservation).ShouldEqual((ObserverSubscriberState.Ok, (EventSequenceNumber)2UL));
}
