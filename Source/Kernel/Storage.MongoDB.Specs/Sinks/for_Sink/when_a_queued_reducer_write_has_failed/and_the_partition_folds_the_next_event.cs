// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Globalization;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Observation.Reducers;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_a_queued_reducer_write_has_failed;

[Collection(MongoDBCollection.Name)]
public class and_the_partition_folds_the_next_event(MongoDBFixture fixture) : for_Sink.given.a_mongo_sink_with_partition_retries(fixture)
{
    const string SchemaJson = """{"type":"object","properties":{"total":{"type":"integer","format":"int32"},"history":{"type":"string"}}}""";

    ReducerPipeline _pipeline = default!;

    async Task Establish()
    {
        var readModel = await CreateSink(ReadModelObserverType.Reducer, SchemaJson);
        var converter = new ExpandoObjectConverter(new TypeFormats());
        var compliance = new ReadModelsCompliance(Substitute.For<IJsonSchemaMetadataManager>(), converter);
        _pipeline = new ReducerPipeline(readModel, Sink, new ObjectComparer(), compliance, "store", "namespace", () => Task.CompletedTask);

        await Deliver(EventAt("p", 1UL), Reduce);
        await ValidateWith(new BsonDocument("history", new BsonDocument("$ne", "1,10")));
        await _pipeline.BeginBulk();
        await Deliver(EventAt("p", 10UL), Reduce);
    }

    async Task Because()
    {
        await DrainWith(EventAt("q", 13UL), "q");
        await Deliver(EventAt("p", 11UL), Reduce);
        Record(await _pipeline.EndBulk());
        await ValidateWith(new BsonDocument());
        await RetryReportedPartitions();
    }

    [Fact] async Task should_store_every_event_in_fold_order() => (await Document("p"))["history"].AsString.ShouldEqual("1,10,11");
    [Fact] void should_succeed_on_retry() => RetryFailures.ShouldBeEmpty();

    static AppendedEvent EventAt(EventSourceId source, EventSequenceNumber position) =>
        new(EventContext.EmptyWithEventSourceId(source) with { SequenceNumber = position }, new ExpandoObject());

    static Task<ReducerSubscriberResult> Fold(IEnumerable<AppendedEvent> events, ExpandoObject? initial)
    {
        var lastPosition = events.Single().Context.SequenceNumber;
        var position = lastPosition.Value.ToString(CultureInfo.InvariantCulture);
        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)["history"] = initial is null
            ? position
            : $"{((IDictionary<string, object?>)initial)["history"]},{position}";
        return Task.FromResult(new ReducerSubscriberResult(ObserverSubscriberResult.Ok(lastPosition), state));
    }

    async Task<IEnumerable<FailedPartition>> Reduce(AppendedEvent @event)
    {
        try
        {
            await _pipeline.Reduce(new([@event], @event.Context.EventSourceId), Fold, createNotification: false);
            return [];
        }
        catch (ReducerSinkWriteFailed failure)
        {
            return failure.FailedPartitions;
        }
    }
}
