// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Schemas.for_JsonSchemaMetadataManager;

namespace Cratis.Chronicle.ReadModelExplorer.for_ReadModelSnapshot.when_getting_all_snapshots_for_a_read_model;

public class and_a_protected_value_is_erased : given.a_projection_with_a_history
{
    ReadModelSnapshot _snapshot = null!;
    object? _projectedReference;

    async Task Establish()
    {
        var store = _storage.GetEventStore("test-store");
        var definition = await store.ReadModels.Get("test-read-model");
        var schema = definition.GetSchemaForLatestGeneration();
        var reference = new JsonSchemaProperty("reference", new JsonObject { ["type"] = "string", ["format"] = "guid" }, schema);
        when_releasing_values_for_the_client.Mark(reference);
        schema.Properties.Add(reference.Name, reference);
        schema.Properties.Add("date", new JsonSchemaProperty("date", new JsonObject { ["type"] = "string", ["format"] = "date" }, schema));
        var eventType = (await _projection.GetEventTypes()).Single();
        store.EventTypes.GetFor(Arg.Any<IEnumerable<EventType>>()).Returns([
            new EventTypeSchema(eventType, EventTypeOwner.Server, EventTypeSource.Code, schema)
        ]);
        _eventCompliance.Release(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<IDictionary<EventType, EventTypeSchema>>())
            .Returns(call => call.Arg<IEnumerable<AppendedEvent>>().Select(@event =>
            {
                var released = new ExpandoObject();
                ((IDictionary<string, object?>)released)["reference"] = string.Empty;
                return @event with { Content = released, Context = @event.Context with { EventType = eventType, Subject = "erased" } };
            }).ToArray());
        _projection.ProcessForSingleReadModel(Arg.Any<EventStoreNamespaceName>(), Arg.Any<ExpandoObject>(), Arg.Any<IEnumerable<AppendedEvent>>())
            .Returns(call =>
            {
                var content = call.Arg<IEnumerable<AppendedEvent>>().Single().Content;
                _projectedReference = ((IDictionary<string, object?>)content)["reference"];
                IDictionary<string, object?> state = new ExpandoObject();
                state["reference"] = _projectedReference;
                state["date"] = "1990-01-02T12:00:00";
                return (ExpandoObject)state;
            });
    }

    async Task Because() => _snapshot = (await AllSnapshots(nameof(ReadModelSnapshotGrouping.Event))).First();

    [Fact] void should_return_a_readable_snapshot() => JsonSerializer.Deserialize<JsonElement>(_snapshot.Instance).GetProperty("reference").GetGuid().ShouldEqual(Guid.Empty);
    [Fact] void should_return_the_date_without_a_time() => JsonSerializer.Deserialize<JsonElement>(_snapshot.Instance).GetProperty("date").GetString().ShouldEqual("1990-01-02");
    [Fact] void should_return_a_readable_event() => JsonSerializer.Deserialize<JsonElement>(_snapshot.Events.Single().Content).GetProperty("reference").GetGuid().ShouldEqual(Guid.Empty);
    [Fact] void should_project_the_original_release() => _projectedReference.ShouldEqual(string.Empty);
}
