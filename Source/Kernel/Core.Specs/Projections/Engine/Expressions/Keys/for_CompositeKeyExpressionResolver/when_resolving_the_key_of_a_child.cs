// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.Engine.Expressions.Keys.for_CompositeKeyExpressionResolver;

public class when_resolving_the_key_of_a_child : given.a_resolver
{
    JsonSchemaProperty _numberSchema;
    JsonSchemaProperty _ownerSchema;

    async Task Establish()
    {
        var childSchema = await JsonSchema.FromJsonAsync(
            """
            {
              "type": "object",
              "properties": {
                "key": {
                  "type": "object",
                  "properties": {
                    "owner": { "type": "string" },
                    "number": { "type": "integer", "format": "int32" }
                  }
                }
              }
            }
            """);

        _projection.HasParent.Returns(true);
        _projection.TargetReadModelSchema.Returns(childSchema);
        _eventValueProviderResolvers.Resolve(Arg.Do<JsonSchemaProperty>(schema => _ownerSchema = schema), "owner").Returns(_ => "acme");
        _eventValueProviderResolvers.Resolve(Arg.Do<JsonSchemaProperty>(schema => _numberSchema = schema), "number").Returns(_ => 7);
    }

    void Because() => _resolver.Resolve(_projection, "$composite(Key, owner=owner,number=number)", new PropertyPath("key"));

    [Fact] void should_resolve_the_number_with_the_schema_of_the_child() => _numberSchema.Type.ShouldEqual(JsonObjectType.Integer);
    [Fact] void should_resolve_the_text_with_the_schema_of_the_child() => _ownerSchema.Type.ShouldEqual(JsonObjectType.String);
}
