// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.InMemory.Sinks;

namespace Cratis.Chronicle.Observation.Reducers.for_ReducerPipeline.when_delivering_events_again_after_a_resume.given;

public class a_counting_reducer : Specification
{
    protected const string Partition = "partition";

    static readonly EventStoreName _eventStore = "store";
    static readonly EventStoreNamespaceName _namespace = "namespace";

    protected ReducerPipeline _pipeline;
    InMemorySink _sink;

    protected long Count => Convert.ToInt64(((IDictionary<string, object?>)_sink.Collection[Partition])["count"]);

    void Establish()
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
        _pipeline = new ReducerPipeline(definition, _sink, new ObjectComparer(), compliance, _eventStore, _namespace, () => Task.CompletedTask);
    }

    protected static ReducerContext BatchOf(params ulong[] sequenceNumbers) =>
        new([.. sequenceNumbers.Select(CreateEvent)], (Key)Partition);

    protected Task Reduce(ReducerContext context) =>
        _pipeline.Reduce(context, (events, initial) => Task.FromResult(Fold(events, initial)));

    protected Task ReducePage(ReducerContext context) =>
        _pipeline.ReducePage([context], partitions =>
        {
            IReadOnlyDictionary<Key, ReducerSubscriberResult> results = partitions.ToDictionary(_ => _.Key, _ => Fold(_.Events, _.InitialState));
            return Task.FromResult(results);
        });

    static ReducerSubscriberResult Fold(IEnumerable<AppendedEvent> events, ExpandoObject? initial)
    {
        var count = initial is not null && ((IDictionary<string, object?>)initial).TryGetValue("count", out var value) ? Convert.ToInt64(value) : 0L;
        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)["count"] = count + events.Count();
        return new(ObserverSubscriberResult.Ok(events.Last().Context.SequenceNumber), state);
    }

    static AppendedEvent CreateEvent(ulong sequenceNumber) =>
        new(
            EventContext.From(
                _eventStore,
                _namespace,
                EventType.Unknown,
                EventSourceType.Default,
                Partition,
                EventStreamType.All,
                EventStreamId.Default,
                sequenceNumber,
                CorrelationId.NotSet),
            new ExpandoObject());
}
