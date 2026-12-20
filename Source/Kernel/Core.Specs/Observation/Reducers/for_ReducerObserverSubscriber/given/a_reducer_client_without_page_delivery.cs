// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Configuration;
using NSubstitute.ClearExtensions;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.given;

/// <summary>
/// A subscriber for a reducer whose client declared no page delivery, recording every call the client is sent.
/// Every empty event counts as two bytes against a byte bound.
/// </summary>
public class a_reducer_client_without_page_delivery : a_subscriber_with_a_cached_pipeline
{
    protected readonly List<ulong[]> _calls = [];
    protected ObserverSubscriberResult _result;

    protected static AppendedEvent[] Events(int count) =>
        [.. Enumerable.Range(1, count).Select(_ => AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(new EventType("the-event", 1), (ulong)_))];

    protected string CallsAsText() => string.Join('|', _calls.Select(_ => string.Join(',', _)));

    protected void Configure(Observers observers, long stateSize = 0)
    {
        _configuration.GetFor(Arg.Any<string>()).Returns(observers);
        _firstPipeline.StateSizeOf(Arg.Any<Key>()).Returns(stateSize);
        _firstPipeline.Reduce(Arg.Any<ReducerContext>(), Arg.Any<ReducerDelegate>(), Arg.Any<bool>())
            .Returns<Task<ReadModelChangeNotification?>>(async call =>
            {
                await call.Arg<ReducerDelegate>()(call.Arg<ReducerContext>().Events, null);
                return null;
            });
        _mediator.ClearSubstitute();
        _mediator.When(mediator => mediator.OnNext(Arg.Any<ReducerId>(), Arg.Any<ConnectionId>(), Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<ReduceOperation>(), Arg.Any<TaskCompletionSource<ReducerSubscriberResult>>()))
            .Do(call =>
            {
                var sequenceNumbers = call.Arg<ReduceOperation>().Events.Select(_ => _.Context.SequenceNumber.Value).ToArray();
                _calls.Add(sequenceNumbers);
                call.Arg<TaskCompletionSource<ReducerSubscriberResult>>().SetResult(new ReducerSubscriberResult(ObserverSubscriberResult.Ok(sequenceNumbers[^1]), null));
            });
    }

    protected async Task Deliver(AppendedEvent[] events, ObservationOrigin origin = ObservationOrigin.CatchUp) =>
        _result = await _subscriber.OnNext("the-partition", events, new ObserverSubscriberContext(new ConnectedClient { ConnectionId = "A" }) { Origin = origin });
}
