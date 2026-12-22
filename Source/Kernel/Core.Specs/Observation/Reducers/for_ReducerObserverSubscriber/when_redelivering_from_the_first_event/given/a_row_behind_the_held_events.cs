// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.InMemory.Sinks;
using NSubstitute.ClearExtensions;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_redelivering_from_the_first_event.given;

/// <summary>
/// The row has folded the events 1 to 45. The events 46 to 51 were held back while the partition was replaying.
/// </summary>
public class a_row_behind_the_held_events : for_ReducerObserverSubscriber.given.a_subscriber_with_a_cached_pipeline
{
    protected const int LastEventInTheRow = 45;
    protected const int LastHeldEvent = 51;
    static readonly EventStoreName _eventStore = "the-store";
    static readonly EventStoreNamespaceName _namespace = "the-namespace";
    protected readonly List<int> _batches = [];
    protected ObserverSubscriberResult _result;
    InMemorySink _sink;

    protected long Count => CountOf(_sink.Collection["the-partition"]);

    async Task Establish()
    {
        var definition = new ReadModelDefinition(
            "counter",
            "Counters",
            "Counter",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Reducer,
            "counter-reducer",
            new SinkDefinition(SinkConfigurationId.None, WellKnownSinkTypes.InMemory),
            new Dictionary<ReadModelGeneration, JsonSchema> { { (ReadModelGeneration)1, new JsonSchema() } },
            []);
        var compliance = Substitute.For<IReadModelsCompliance>();
        compliance.Apply(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Arg.Any<string>(), Arg.Any<ExpandoObject>())
            .Returns(callInfo => Task.FromResult((ExpandoObject)callInfo[4]));
        compliance.Release(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Arg.Any<ExpandoObject>())
            .Returns(callInfo => Task.FromResult((ExpandoObject)callInfo[3]));
        _sink = new InMemorySink(definition, new TypeFormats());
        var pipeline = new ReducerPipeline(definition, _sink, new ObjectComparer(), compliance, _eventStore, _namespace, () => Task.CompletedTask);
        _firstPipeline.Reduce(Arg.Any<ReducerContext>(), Arg.Any<ReducerDelegate>(), Arg.Any<bool>())
            .Returns(call => pipeline.Reduce(call.Arg<ReducerContext>(), call.Arg<ReducerDelegate>(), call.Arg<bool>()));

        _mediator.ClearSubstitute();
        _mediator.GetPageDelivery(Arg.Any<ReducerId>(), Arg.Any<ConnectionId>(), Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>())
            .Returns(new PageDeliveryDefinition(MaxEventsPerPage: 1000));
        _mediator.When(mediator => mediator.OnNext(Arg.Any<ReducerId>(), Arg.Any<ConnectionId>(), Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<ReduceOperation>(), Arg.Any<TaskCompletionSource<ReducerSubscriberResult>>()))
            .Do(call =>
            {
                var operation = call.Arg<ReduceOperation>();
                var initial = CountOf(operation.InitialState);
                _batches.Add(operation.Events.Count());
                var state = new ExpandoObject();
                ((IDictionary<string, object?>)state)["count"] = initial + operation.Events.Count();
                call.Arg<TaskCompletionSource<ReducerSubscriberResult>>().SetResult(new(ObserverSubscriberResult.Ok(operation.Events.Last().Context.SequenceNumber), state));
            });

        await Deliver(LastEventInTheRow, ObservationOrigin.CatchUp);
        _batches.Clear();
    }

    protected async Task Deliver(int last, ObservationOrigin origin) => _result = await _subscriber.OnNext(
        "the-partition",
        [.. Enumerable.Range(1, last).Select(sequenceNumber => CreateEvent((ulong)sequenceNumber))],
        new ObserverSubscriberContext(new ConnectedClient { ConnectionId = "A" }) { Origin = origin });

    static long CountOf(ExpandoObject? state) =>
        state is not null && ((IDictionary<string, object?>)state).TryGetValue("count", out var value) ? Convert.ToInt64(value) : 0L;

    static AppendedEvent CreateEvent(ulong sequenceNumber) =>
        new(
            EventContext.From(
                _eventStore,
                _namespace,
                EventType.Unknown,
                EventSourceType.Default,
                "the-partition",
                EventStreamType.All,
                EventStreamId.Default,
                sequenceNumber,
                CorrelationId.NotSet),
            new ExpandoObject());
}
