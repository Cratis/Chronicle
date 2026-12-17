// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.Engine.for_PropertyMappers;

public class when_projecting_old_and_new_payloads_of_an_evolved_generation : Specification
{
    readonly ExpandoObject _result = new();
    readonly TypeFormats _typeFormats = new();
    JsonSchema _schema;

    void Establish()
    {
        var stored = JsonSchema.FromJson("""{"type":"object"}""");
        var incoming = JsonSchema.FromJson("""{"type":"object","required":["quantity"],"properties":{"quantity":{"type":"integer","default":42}}}""");
        _schema = SchemaEvolution.KeepAdditionsOptional(stored, incoming);
    }

    void Because()
    {
        var converter = new ExpandoObjectConverter(_typeFormats);
        var defaults = new EventContentDefaults(_typeFormats);
        var addQuantity = PropertyMappers.AddWithEventValueProvider(_typeFormats, "total", _schema.Properties["quantity"], EventValueProviders.EventContent("quantity"));
        foreach (var payload in new[] { "{}", """{"quantity":3}""" })
        {
            var stored = new AppendedEvent(EventContext.Empty, converter.ToExpandoObject(JsonNode.Parse(payload)!.AsObject(), _schema));
            addQuantity(defaults.Fill(stored, _schema), _result, ArrayIndexers.NoIndexers);
        }
    }

    [Fact] void should_sum_the_old_events_default_and_the_new_events_value() => ((IDictionary<string, object?>)_result)["total"].ShouldEqual(45);
}
