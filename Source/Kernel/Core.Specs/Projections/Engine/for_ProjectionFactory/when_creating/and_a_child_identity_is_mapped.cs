// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating;

public class and_a_child_identity_is_mapped : given.a_keyed_projection_pipeline
{
    static IDictionary<string, object?> Identity(IDictionary<string, object?> note) => (IDictionary<string, object?>)note["id"]!;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    async Task should_keep_children_with_different_unreadable_tenants_independently_addressable(bool autoMap)
    {
        _readModel.Schemas[ReadModelGeneration.First] = JsonSchema.FromJson("""
            {"type":"object","properties":{
              "id":{"type":"string"},
              "notes":{"type":"array","items":{"type":"object","properties":{
                "id":{"type":"object","properties":{
                  "tenant":{"type":"string","format":"guid"},"itemId":{"type":"integer"}
                }},
                "text":{"type":"string"}
              }}}
            }}
            """);
        var properties = new Dictionary<PropertyPath, string> { ["text"] = "text" };
        if (!autoMap)
        {
            properties["id.tenant"] = "id.tenant";
        }

        var notes = Child() with
        {
            AutoMap = autoMap ? AutoMap.Enabled : AutoMap.Disabled,
            From = new Dictionary<EventType, FromDefinition> { [_childUpdated] = new(properties, "id", "$eventSourceId") },
            RemovedWith = new Dictionary<EventType, RemovedWithDefinition> { [_unrelated] = new("id", "$eventSourceId") }
        };
        SetNotes(notes);
        var eventSchema = JsonSchema.FromJson("""
            {"type":"object","properties":{
              "id":{"type":"object","properties":{"tenant":{"type":"string"},"itemId":{"type":"string"}}},
              "text":{"type":"string"}
            }}
            """);
        await Start(eventTypeSchemas: [new(_childUpdated, EventTypeOwner.Client, EventTypeSource.Code, eventSchema)]);
        var firstId = new { tenant = "not-a-guid", itemId = "7" }.AsExpandoObject();
        var secondId = new { tenant = "also-not-a-guid", itemId = "7" }.AsExpandoObject();

        var firstEvent = Event(_childUpdated, 31, "source", ("id", firstId), ("text", "first"));
        await _pipeline.Handle(firstEvent);
        await Handle(_childUpdated, 32, ("id", secondId), ("text", "second"));
        await Handle(_childUpdated, 33, ("id", firstId), ("text", "renamed"));

        Notes().Select(note => ((string?)Identity(note)["tenant"], (string?)note["text"]))
            .ShouldContainOnly(("not-a-guid", "renamed"), ("also-not-a-guid", "second"));

        await Handle(_unrelated, 34, ("id", firstId));

        var remaining = Notes().Single();
        Identity(remaining)["tenant"].ShouldEqual("also-not-a-guid");
        remaining["text"].ShouldEqual("second");
        var originalIdentity = Identity(firstEvent.Content);
        originalIdentity["tenant"].ShouldEqual("not-a-guid");
        originalIdentity["itemId"].ShouldEqual("7");
    }

    [Fact]
    async Task should_store_null_for_an_unusable_date_mapped_from_a_different_property_than_the_key()
    {
        var childId = _readModel.Schemas[ReadModelGeneration.First].Properties["notes"].Item!.Properties["id"];
        childId.Type = JsonObjectType.String;
        childId.Format = "date";
        SetNotes(Child().WithFrom(_childUpdated, new(new Dictionary<PropertyPath, string> { ["id"] = "mappedDate" }, "keyDate", "$eventSourceId")));
        await Start();

        var result = await _pipeline.Handle(Event(_childUpdated, 31, "source", ("keyDate", new DateOnly(2026, 12, 29)), ("mappedDate", "not-a-date")));

        result.IsUnresolvable.ShouldBeFalse();
        result.FailedPartitions.ShouldBeEmpty();
        Notes().Single()["id"].ShouldBeNull();
    }

    IEnumerable<IDictionary<string, object?>> Notes() => ((IEnumerable<ExpandoObject>)RowFor("source")["notes"]!).Cast<IDictionary<string, object?>>();

    void SetNotes(ChildrenDefinition notes) => _definition = _definition.WithoutFrom() with
    {
        FromEvery = new(new Dictionary<PropertyPath, string>(), false),
        Children = new Dictionary<PropertyPath, ChildrenDefinition> { ["notes"] = notes }
    };
}
