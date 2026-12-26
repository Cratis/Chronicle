// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reactors;

namespace Cratis.Chronicle.Observation.Reactors.Clients.for_ReactorObserverSubscriber;

public class when_a_partition_of_split_pages_fails_reporting_its_last_event : given.a_subscriber
{
    ObserverPageResult _result;

    void Establish()
    {
        _mediator.GetPageDelivery(Arg.Any<ReactorId>(), Arg.Any<ConnectionId>(), Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>())
            .Returns(new PageDeliveryDefinition(MaxEventsPerPage: 2));
        _mediator.When(mediator => mediator.OnNextPage(
            Arg.Any<ReactorId>(),
            Arg.Any<ConnectionId>(),
            Arg.Any<EventStoreName>(),
            Arg.Any<EventStoreNamespaceName>(),
            Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(),
            Arg.Any<IReadOnlyDictionary<Key, TaskCompletionSource<ObserverSubscriberResult>>>(),
            Arg.Any<TimeSpan?>(),
            Arg.Any<ObservationOrigin>()))
            .Do(call =>
            {
                var completions = call.Arg<IReadOnlyDictionary<Key, TaskCompletionSource<ObserverSubscriberResult>>>();
                foreach (var batch in call.Arg<IReadOnlyList<ObserverPartitionBatch>>())
                {
                    var last = batch.Events[^1].Context.SequenceNumber;
                    completions[batch.Partition].SetResult(last == (EventSequenceNumber)4UL
                        ? ObserverSubscriberResult.Failed(last, "Handler failed")
                        : ObserverSubscriberResult.Ok(last));
                }
            });
    }

    async Task Because() => _result = await _subscriber.OnNextPartitions(
        [new((Key)"first", Events(1, 4)), new((Key)"second", Events(5, 2))], _context);

    static AppendedEvent[] Events(int first, int count) =>
        [.. Enumerable.Range(first, count).Select(_ => AppendedEvent.EmptyWithEventSequenceNumber((ulong)_))];

    [Fact] void should_report_the_event_before_the_failed_one() => _result.Results[(Key)"first"].LastSuccessfulObservation.ShouldEqual((EventSequenceNumber)3UL);
    [Fact] void should_keep_the_answer_of_the_other_partition() => _result.Results[(Key)"second"].LastSuccessfulObservation.ShouldEqual((EventSequenceNumber)6UL);
}
