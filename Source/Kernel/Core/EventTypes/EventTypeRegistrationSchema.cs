// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Contracts.Events;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.EventTypes;

/// <summary>
/// Interprets a wire schema against the generation being registered.
/// </summary>
static class EventTypeRegistrationSchema
{
    /// <summary>
    /// Reads the effective schema, reconciling proposed defaults with the stored generation.
    /// </summary>
    /// <param name="eventTypeId">The event type being registered.</param>
    /// <param name="generation">The wire generation.</param>
    /// <param name="stored">The stored schema, if any.</param>
    /// <param name="allowEvolution">Whether property additions are eligible for in-place evolution.</param>
    /// <returns>The effective schema to compare and register.</returns>
    internal static async Task<JsonSchema> Read(string eventTypeId, EventTypeGenerationDefinition generation, JsonSchema? stored, bool allowEvolution)
    {
        var incoming = await JsonSchema.FromJsonAsync(generation.Schema);
        JsonSchemaAnnotations.RemoveInPlaceAdditionMarkers(incoming);
        incoming.EnsureComplianceMetadata();
        return stored is null ? incoming : ReconcileProperties(eventTypeId, generation, stored, incoming, allowEvolution);
    }

    static JsonSchema ReconcileProperties(string eventTypeId, EventTypeGenerationDefinition generation, JsonSchema stored, JsonSchema incoming, bool allowEvolution)
    {
        var previous = DefaultOnlyPropertyRefinement.Properties(stored.Node).ToDictionary(entry => entry.Path, entry => entry.Node);
        var existingParents = DefaultOnlyPropertyRefinement.Pairs(stored.Node, incoming.Node)
            .Select(pair => pair.Generated).ToHashSet<JsonObject>(ReferenceEqualityComparer.Instance);
        var properties = DefaultOnlyPropertyRefinement.Properties(incoming.Node)
            .Where(property => existingParents.Contains(property.Parent)).ToArray();
        var additions = new List<(string Path, string Name, JsonObject Node, bool RequiredBoolean)>();
        foreach (var property in properties)
        {
            generation.PropertyDefaults.TryGetValue(property.Path, out var proposed);
            if (previous.TryGetValue(property.Path, out var existing))
            {
                ReconcileExisting((property.Parent, property.Name, property.Node), existing, proposed);
            }
            else if (allowEvolution && MergeAddition(property.Parent, property.Name, property.Node, proposed) is { } addition)
            {
                additions.Add((property.Path, property.Name, addition.Node, addition.RequiredBoolean));
            }
        }

        if (additions.Count > 0 && SchemaEvolution.Classify(stored, incoming) == SchemaEvolutionKind.Additive)
        {
            var requiresDefault = generation.PropertiesRequiringDefaults.ToHashSet(StringComparer.Ordinal);
            foreach (var addition in additions)
            {
                ValidateAddition(eventTypeId, (addition.Path, addition.RequiredBoolean), new(addition.Name, addition.Node, incoming), requiresDefault.Contains(addition.Path));
            }
        }

        return incoming;
    }

    static (JsonObject Node, bool RequiredBoolean)? MergeAddition(JsonObject parent, string name, JsonNode? node, string? proposed)
    {
        var requiredBoolean = node is JsonValue && IsRequired(parent, name);
        var defaultValue = proposed is null ? null : JsonNode.Parse(proposed);
        if (node is not JsonObject && defaultValue is null && !requiredBoolean)
        {
            return null;
        }

        var declaration = node as JsonObject ?? WrapBoolean(parent, name, node);
        if (defaultValue is not null)
        {
            declaration["default"] = defaultValue;
        }

        return (declaration, requiredBoolean);
    }

    static bool IsRequired(JsonObject parent, string name) =>
        parent["required"] is JsonArray required && required.Any(entry => entry?.GetValue<string>() == name);

    static void ReconcileExisting((JsonObject Parent, string Name, JsonNode? Node) property, JsonNode? existing, string? proposedDefault)
    {
        if (existing is not JsonObject stored || !stored.TryGetPropertyValue("default", out var recorded))
        {
            return;
        }

        var incoming = property.Node as JsonObject ?? WrapBoolean(property.Parent, property.Name, property.Node);
        if (proposedDefault is not null && JsonNode.Parse(proposedDefault) is { } proposed)
        {
            // Let ordinary schema comparison report a changed default as Breaking.
            incoming["default"] = JsonNode.DeepEquals(recorded, proposed) ? recorded?.DeepClone() : proposed;
        }
        else if (!incoming.ContainsKey("default") && stored[JsonSchemaAnnotations.AddedInPlace] is not null)
        {
            // A client that doesn't send the field cannot remove a default negotiated in place.
            incoming["default"] = recorded?.DeepClone();
        }
    }

    static JsonObject WrapBoolean(JsonObject parent, string name, JsonNode? node)
    {
        // JSON Schema's boolean declarations have equivalent object forms that can carry a default.
        var declaration = node is JsonValue value && value.TryGetValue<bool>(out var allowed) && !allowed
            ? new JsonObject { ["not"] = new JsonObject() }
            : new JsonObject();
        parent["properties"]![name] = declaration;
        return declaration;
    }

    static void ValidateAddition(string eventTypeId, (string Path, bool RequiredBoolean) addition, JsonSchemaProperty property, bool requiresDefault)
    {
        if (property.TryGetDeclaredDefault(out var declared) && declared is not null)
        {
            if (property.HasSchemaMetadata())
            {
                throw new AddedProtectedEventPropertyHasDefault(eventTypeId, property.Name, addition.Path);
            }

            return;
        }
        if (addition.RequiredBoolean)
        {
            throw new AddedRequiredBooleanEventPropertyHasNoDefault(eventTypeId, property.Name, addition.Path);
        }
        if (RequiresValue(property, requiresDefault))
        {
            throw new AddedEventPropertyRequiresDefault(eventTypeId, property.Name, addition.Path, property.HasSchemaMetadata());
        }
    }

    static bool RequiresValue(JsonSchemaProperty property, bool requiresDefault)
    {
        var actual = property.ActualSchema;
        const JsonObjectType referenceTypes = JsonObjectType.String | JsonObjectType.Array | JsonObjectType.Object;
        return requiresDefault ||
            (!property.IsNullable() && !actual.Type.HasFlag(JsonObjectType.Null) &&
             !(actual.Format?.EndsWith('?') ?? false) && (actual.Type & referenceTypes) != JsonObjectType.None);
    }
}
