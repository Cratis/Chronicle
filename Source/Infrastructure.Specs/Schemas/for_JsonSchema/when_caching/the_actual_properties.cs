// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Schemas.for_JsonSchema.when_caching;

public class the_actual_properties : Specification
{
    JsonSchema _schema;
    IReadOnlyDictionary<string, JsonSchemaProperty> _first;
    IReadOnlyDictionary<string, JsonSchemaProperty> _second;

    void Establish() => _schema = JsonSchema.FromJson("""{"properties":{"id":{"type":"string"}}}""");

    void Because()
    {
        _first = _schema.ActualProperties;
        _second = _schema.ActualProperties;
    }

    [Fact] void should_reuse_the_snapshot() => ReferenceEquals(_first, _second).ShouldBeTrue();
    [Fact] void should_expose_the_declared_property() => _second["id"].Type.ShouldEqual(JsonObjectType.String);
}
