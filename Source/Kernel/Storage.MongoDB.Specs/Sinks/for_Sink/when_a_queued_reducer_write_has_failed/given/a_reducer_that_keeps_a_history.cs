// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Globalization;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Observation.Reducers;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_a_queued_reducer_write_has_failed.given;

/// <summary>
/// A reducer pipeline over a real MongoDB sink, whose state lists the position of every event folded into it.
/// </summary>
/// <param name="fixture">The MongoDB server to run against.</param>
public class a_reducer_that_keeps_a_history(MongoDBFixture fixture) : for_Sink.given.a_mongo_sink_with_partition_retries(fixture)
{
    const string SchemaJson = """{"type":"object","properties":{"total":{"type":"integer","format":"int32"},"history":{"type":"string"}}}""";

    protected ReducerPipeline _pipeline = default!;

    async Task Establish()
    {
        var readModel = await CreateSink(ReadModelObserverType.Reducer, SchemaJson);
        var converter = new Json.ExpandoObjectConverter(new TypeFormats());
        var compliance = new ReadModelsCompliance(Substitute.For<IJsonSchemaMetadataManager>(), converter);
        _pipeline = new ReducerPipeline(readModel, Sink, new ObjectComparer(), compliance, "store", "namespace", () => Task.CompletedTask, owner: "the-reducer");
    }

    protected static AppendedEvent EventAt(EventSourceId source, EventSequenceNumber position) =>
        new(EventContext.EmptyWithEventSourceId(source) with { SequenceNumber = position }, new ExpandoObject());

    protected static ReducerContext ContextAt(EventSourceId source, EventSequenceNumber position) => new([EventAt(source, position)], source);

    protected static ReducerSubscriberResult Fold(IEnumerable<AppendedEvent> events, ExpandoObject? initial)
    {
        var lastPosition = events.Single().Context.SequenceNumber;
        var position = lastPosition.Value.ToString(CultureInfo.InvariantCulture);
        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)["history"] = initial is null
            ? position
            : $"{((IDictionary<string, object?>)initial)["history"]},{position}";
        return new(ObserverSubscriberResult.Ok(lastPosition), state);
    }

    /// <summary>
    /// Makes MongoDB reject the state of a partition that holds exactly the given history.
    /// </summary>
    /// <param name="history">The history to reject.</param>
    /// <returns>Awaitable task.</returns>
    protected Task RejectHistory(string history) => ValidateWith(new BsonDocument("history", new BsonDocument("$ne", history)));

    protected async Task<string> HistoryOf(string partition) => (await Document(partition))["history"].AsString;

    protected async Task<IEnumerable<FailedPartition>> Reduce(AppendedEvent @event)
    {
        try
        {
            await _pipeline.Reduce(
                new([@event], @event.Context.EventSourceId),
                (events, initial) => Task.FromResult(Fold(events, initial)),
                createNotification: false);
            return [];
        }
        catch (ReducerSinkWriteFailed failure)
        {
            return failure.FailedPartitions;
        }
    }
}
