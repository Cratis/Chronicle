// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Projections.Engine.Expressions.EventValues;
using Cratis.Chronicle.Schemas;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Setup.Serialization.for_AppendedEventSerializer.when_serializing;

public class and_a_numeric_event_property_may_be_absent : given.a_serializer_for_appended_events
{
    [Theory]
    [InlineData("{}", "Value: ")]
    [InlineData("{\"value\":0}", "Value: 0")]
    void should_preserve_the_difference_after_serialization(string payload, string expected)
    {
        var types = new TypeFormats();
        _schema = _schema with
        {
            Schema = JsonSchema.FromJson("""{"type":"object","properties":{"value":{"type":"integer","format":"int32"}}}""")
        };
        SchemaLookupReturns();
        var content = new ExpandoObjectConverter(types).ToExpandoObject(JsonNode.Parse(payload)!.AsObject(), _schema.Schema);
        var roundTripped = _serializer.Deserialize<AppendedEvent>(Serialize(AnEvent() with { Content = content }));
        var map = new EventValueProviderExpressionResolvers(types, NullLogger<EventValueProviderExpressionResolvers>.Instance).Resolve(new JsonSchemaProperty { Type = JsonObjectType.String }, "`Value: ${value}`");
        map(roundTripped).ShouldEqual(expected);
    }
}
