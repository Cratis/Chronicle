// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Schemas;

/// <summary>
/// Compares the content of schemas that can have been through a storage.
/// </summary>
public static class JsonSchemaContentExtensions
{
    /// <summary>
    /// Determines whether two schemas have the same content.
    /// </summary>
    /// <param name="schema">The schema.</param>
    /// <param name="other">The schema to compare with.</param>
    /// <returns>Whether the content is the same.</returns>
    /// <remarks>
    /// A storage can write a number back in another form, such as 19.9 for 19.90, so numbers are the same when
    /// their exact values are. The order of the properties is part of the content.
    /// </remarks>
    public static bool HasSameContentAs(this JsonSchema schema, JsonSchema other) =>
        schema.ToJson() == other.ToJson() || SameContent(schema.Node, other.Node);

    static bool SameContent(JsonNode? first, JsonNode? second) => (first, second) switch
    {
        (JsonObject left, JsonObject right) =>
            left.Count == right.Count &&
            left.Zip(right).All(pair => pair.First.Key == pair.Second.Key && SameContent(pair.First.Value, pair.Second.Value)),
        (JsonArray left, JsonArray right) =>
            left.Count == right.Count &&
            left.Zip(right).All(pair => SameContent(pair.First, pair.Second)),
        _ => JsonNode.DeepEquals(first, second)
    };
}
