// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating;

public class and_a_child_key_is_written_into_state : given.a_keyed_projection_pipeline
{
    AppendedEvent _childEvent;

    async Task Establish()
    {
        _readModel.Schemas[ReadModelGeneration.First] = await JsonSchema.FromJsonAsync("""
            {"type":"object","properties":{
              "id":{"type":"string"},
              "notes":{"type":"array","items":{"type":"object","properties":{
                "id":{"type":"object","properties":{"tenant":{"type":"string"}}}
              }}}
            }}
            """);
        _definition = _definition.WithoutFrom().WithChild("notes", Child().WithFrom(
            _childUpdated, new(new Dictionary<PropertyPath, string> { ["id.tenant"] = "mappedTenant" }, "id", "$eventSourceId"))) with
        {
            FromEvery = new(new Dictionary<PropertyPath, string>(), false)
        };
        await Start();
        _childEvent = Event(_childUpdated, 31, "source", ("id", new { tenant = "A" }.AsExpandoObject()), ("mappedTenant", "B"));
    }

    async Task Because() => await _pipeline.Handle(_childEvent);

    [Fact]
    void should_write_the_mapped_identity_without_changing_the_event()
    {
        Tenant(((IEnumerable)RowFor("source")["notes"]!).Cast<IDictionary<string, object?>>().Single()).ShouldEqual("B");
        Tenant(_childEvent.Content).ShouldEqual("A");
    }

    static object? Tenant(IDictionary<string, object?> state) => ((IDictionary<string, object?>)state["id"]!)["tenant"];
}
