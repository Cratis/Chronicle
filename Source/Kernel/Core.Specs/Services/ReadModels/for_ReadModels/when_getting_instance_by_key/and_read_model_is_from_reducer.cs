// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Schemas.for_JsonSchemaMetadataManager;
using Cratis.Chronicle.Schemas.for_JsonSchemaMetadataManager.given;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.ReadModels;

namespace Cratis.Chronicle.Services.ReadModels.for_ReadModels.when_getting_instance_by_key;

public class and_read_model_is_from_reducer : given.all_dependencies
{
    GetInstanceByKeyResponse _result = null!;
    JsonElement _deliveredContent;

    async Task Establish()
    {
        _readModelDefinition = _readModelDefinition with
        {
            ObserverType = Concepts.ReadModels.ReadModelObserverType.Reducer,
            ObserverIdentifier = "my-reducer"
        };
        var readModelSchema = _readModelDefinition.GetSchemaForLatestGeneration();
        readModelSchema.Properties.Add("date", new JsonSchemaProperty("date", new JsonObject { ["type"] = "string", ["format"] = "date" }, readModelSchema));
        _readModel.GetDefinition().Returns(_readModelDefinition);

        var observer = Substitute.For<IObserver>();
        _grainFactory.GetGrain<IObserver>(Arg.Any<string>()).Returns(observer);

        var reducerEventType = ClientReleaseFixture.Type;
        var schema = when_releasing_values_for_the_client.SchemaFor(typeof(Registered));
        when_releasing_values_for_the_client.Mark(schema.Properties["reference"]);
        var fixture = new ClientReleaseFixture(schema);
        _service = CreateService(Substitute.For<IReadModelSinkProvenance>(), fixture.Compliance);
        var types = Substitute.For<IEventTypesStorage>();
        _eventStoreStorage.EventTypes.Returns(types);
        types.GetFor(Arg.Any<IEnumerable<EventType>>()).Returns([fixture.Registration]);
        types.GetDefinition(reducerEventType.Id).Returns(new EventTypeDefinition(reducerEventType.Id, EventTypeOwner.Client, false, [new(reducerEventType.Generation, schema)], []));
        observer.GetSubscription().Returns(new ObserverSubscription(
            "my-reducer",
            new ObserverKey("my-reducer", "test-store", "test-namespace", "event-log"),
            [reducerEventType],
            typeof(IReducerObserverSubscriber),
            SiloAddress.Zero,
            new ConnectedClient { ConnectionId = "connection-id" }));
        observer.GetEventTypes().Returns([reducerEventType]);

        var eventSequenceStorage = Substitute.For<IEventSequenceStorage>();
        var stored = await fixture.Store(new() { ["reference"] = Guid.NewGuid() }, "read-model-key", 42, erased: true);
        eventSequenceStorage.GetFromSequenceNumber(EventSequenceNumber.First, eventSourceId: Arg.Any<EventSourceId?>(), eventTypes: Arg.Any<IEnumerable<EventType>>())
            .Returns(_ =>
            {
                var cursor = Substitute.For<IEventCursor>();
                cursor.MoveNext().Returns(true, false);
                cursor.Current.Returns([stored]);
                return Task.FromResult(cursor);
            });
        _namespaceStorage.GetEventSequence("event-log").Returns(eventSequenceStorage);

        var readModelDefinitionsStorage = Substitute.For<IReadModelDefinitionsStorage>();
        _eventStoreStorage.ReadModels.Returns(readModelDefinitionsStorage);
        readModelDefinitionsStorage.Get(_readModelDefinition.Identifier).Returns(_readModelDefinition);

        _reducerMediator
            .When(_ => _.OnNext(
                "my-reducer",
                "connection-id",
                "test-store",
                "test-namespace",
                Arg.Any<ReduceOperation>(),
                Arg.Any<TaskCompletionSource<ReducerSubscriberResult>>()))
            .Do(call =>
            {
                var operation = call.Arg<ReduceOperation>();
                _deliveredContent = JsonSerializer.SerializeToElement(operation.Events.Single().Content);
                var state = new ExpandoObject();
                var values = (IDictionary<string, object?>)state;
                values["name"] = "FromReducer";
                values["date"] = "1990-01-02T12:00:00";
                var tcs = call.Arg<TaskCompletionSource<ReducerSubscriberResult>>();
                tcs.SetResult(new(ObserverSubscriberResult.Ok(42), state));
            });

        _expandoObjectConverter.ToJsonObject(Arg.Any<ExpandoObject>(), Arg.Any<Schemas.JsonSchema>())
            .Returns(call =>
            {
                var jsonObject = new JsonObject();
                foreach (var (key, value) in (IDictionary<string, object?>)call.Arg<ExpandoObject>())
                {
                    jsonObject[key] = value?.ToString();
                }

                return jsonObject;
            });
    }

    async Task Because() => _result = await _service.GetInstanceByKey(new()
    {
        EventStore = "test-store",
        Namespace = "test-namespace",
        ReadModelIdentifier = _readModelDefinition.Identifier,
        EventSequenceId = "event-log",
        ReadModelKey = "read-model-key"
    });

    [Fact] void should_deliver_a_readable_reference() => _deliveredContent.GetProperty("reference").GetGuid().ShouldEqual(Guid.Empty);
    [Fact] void should_return_reduced_read_model_json() => JsonSerializer.Deserialize<JsonElement>(_result.ReadModel).GetProperty("name").GetString().ShouldEqual("FromReducer");
    [Fact] void should_return_processed_event_count() => _result.ProjectedEventsCount.ShouldEqual(1UL);
    [Fact] void should_return_last_handled_sequence_number() => _result.LastHandledEventSequenceNumber.ShouldEqual(42UL);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_return_the_date_without_a_time(bool allInstances)
    {
        var json = _result.ReadModel;
        if (allInstances)
        {
            var response = await _service.GetAllInstances(new()
            {
                EventStore = "test-store",
                Namespace = "test-namespace",
                ReadModelIdentifier = _readModelDefinition.Identifier,
                EventSequenceId = "event-log",
                EventCount = ulong.MaxValue
            });
            json = response.Instances.Single();
        }

        JsonSerializer.Deserialize<JsonElement>(json).GetProperty("date").GetString().ShouldEqual("1990-01-02");
    }

    public record Registered(Guid Reference);
}
