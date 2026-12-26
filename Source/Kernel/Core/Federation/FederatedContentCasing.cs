// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// Gives the content of a federated event the property names its receiving event store knows the event type by.
/// </summary>
/// <remarks>
/// The naming policy of a client decides how it names the properties of an event type, so the producer and the consumer
/// of one public event type can register the same type with a capitalized and an uncapitalized property name. Both are the same
/// contract, and the consumer's schema is the one the inbox validates against.
/// </remarks>
static class FederatedContentCasing
{
    /// <summary>
    /// Renames the properties of the content that match a property of the schema ignoring case, to the name the schema gives it.
    /// </summary>
    /// <param name="content">The <see cref="JsonObject"/> to conform. It is changed in place.</param>
    /// <param name="schema">The <see cref="JsonSchema"/> the receiving event store holds for the event type.</param>
    /// <returns>The same <see cref="JsonObject"/>.</returns>
    public static JsonObject Conform(JsonObject content, JsonSchema schema)
    {
        var properties = schema.ActualTypeSchema.FlattenedProperties;
        if (properties.Count == 0)
        {
            return content;
        }

        foreach (var (name, value) in content.ToList())
        {
            var property = properties.FirstOrDefault(_ => _.Name == name)
                ?? properties.FirstOrDefault(_ => string.Equals(_.Name, name, StringComparison.OrdinalIgnoreCase));
            if (property is null)
            {
                continue;
            }

            if (property.Name != name)
            {
                content.Remove(name);
                content[property.Name] = value;
            }

            Descend(value, property);
        }

        return content;
    }

    static void Descend(JsonNode? value, JsonSchema schema)
    {
        switch (value)
        {
            case JsonObject nested:
                Conform(nested, schema.ActualTypeSchema);
                break;

            case JsonArray items when schema.IsArray && (schema.Item?.Reference ?? schema.Item) is { } itemSchema:
                foreach (var item in items)
                {
                    Descend(item, itemSchema);
                }

                break;
        }
    }
}
