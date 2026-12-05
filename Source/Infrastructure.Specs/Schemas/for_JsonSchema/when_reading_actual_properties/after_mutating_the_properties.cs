// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Schemas.for_JsonSchema.when_reading_actual_properties;

public class after_mutating_the_properties : Specification
{
    public enum Mutation
    {
        Add = 0,
        AddPair = 1,
        Replace = 2,
        Remove = 3,
        RemovePair = 4,
        Clear = 5
    }

    [Theory]
    [InlineData(Mutation.Add, JsonObjectType.String, JsonObjectType.Boolean)]
    [InlineData(Mutation.AddPair, JsonObjectType.String, JsonObjectType.Boolean)]
    [InlineData(Mutation.Replace, JsonObjectType.Boolean, null)]
    [InlineData(Mutation.Remove, null, null)]
    [InlineData(Mutation.RemovePair, null, null)]
    [InlineData(Mutation.Clear, null, null)]
    public void should_refresh_the_snapshot_without_changing_the_previous_one(Mutation mutation, JsonObjectType? firstType, JsonObjectType? secondType)
    {
        var schema = JsonSchema.FromJson("""{"properties":{"first":{"type":"string"}}}""");
        var previous = schema.ActualProperties;

        Mutate(schema.Properties, mutation);

        var current = schema.ActualProperties;
        (current.GetValueOrDefault("first")?.Type).ShouldEqual(firstType);
        (current.GetValueOrDefault("second")?.Type).ShouldEqual(secondType);
        previous.Count.ShouldEqual(1);
        previous["first"].Type.ShouldEqual(JsonObjectType.String);
    }

    static void Mutate(IDictionary<string, JsonSchemaProperty> properties, Mutation mutation)
    {
        var replacement = new JsonSchemaProperty { Type = JsonObjectType.Boolean };
        switch (mutation)
        {
            case Mutation.Add:
                properties.Add("second", replacement);
                break;
            case Mutation.AddPair:
                properties.Add(new KeyValuePair<string, JsonSchemaProperty>("second", replacement));
                break;
            case Mutation.Replace:
                properties["first"] = replacement;
                break;
            case Mutation.Remove:
                properties.Remove("first");
                break;
            case Mutation.RemovePair:
                properties.Remove(new KeyValuePair<string, JsonSchemaProperty>("first", properties["first"]));
                break;
            case Mutation.Clear:
                properties.Clear();
                break;
        }
    }
}
