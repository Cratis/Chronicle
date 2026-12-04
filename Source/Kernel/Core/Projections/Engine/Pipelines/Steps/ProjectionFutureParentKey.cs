// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps;

/// <summary>
/// Encodes the awaited parent identity using the read model's schema.
/// </summary>
internal static class ProjectionFutureParentKey
{
    /// <summary>
    /// Gets the canonical key for a future that awaits a parent collection item.
    /// </summary>
    /// <param name="key">The original parent key.</param>
    /// <param name="parentPath">The persisted parent collection path.</param>
    /// <param name="identifierPath">The full schema path to the awaited parent's identifier.</param>
    /// <param name="readModel">The root read model whose schema contains the full identifier path.</param>
    /// <param name="typeFormats">The projection's schema type formats.</param>
    /// <returns>The canonical key, or null when it cannot be typed without loss.</returns>
    /// <remarks>
    /// String equality is used only for typed-equal keys. Root paths, unknown types and unsupported or lossy conversions
    /// fall back to the original key and existing matching rules. This encoding does not replace <see cref="Dynamic.KeyValueEquality"/>.
    /// </remarks>
    internal static string? Canonical(Key key, PropertyPath parentPath, PropertyPath identifierPath, ReadModelDefinition? readModel, ITypeFormats typeFormats)
    {
        if (parentPath.IsRoot || !parentPath.IsSet || !identifierPath.IsSet || readModel is null || key.Value is null)
        {
            return null;
        }

        try
        {
            var property = FindProperty(readModel.GetSchemaForLatestGeneration(), identifierPath);
            if (property is null) return null;

            var value = key.Value.IsConcept() ? key.Value.GetConceptValue() : key.Value;
            if (value is string text && TargetType(property, typeFormats) == typeof(string))
            {
                return text.Contains('\0', StringComparison.Ordinal) ? null : text;
            }

            var element = value is string json && property.ActualSchema.Type.HasFlag(JsonObjectType.Object)
                ? JsonSerializer.Deserialize<JsonElement>(json)
                : JsonSerializer.SerializeToElement(value);
            return Render(element, property, typeFormats);
        }
        catch (Exception)
        {
            // Canonicalization is optional; schema and conversion failures must not prevent deferral.
            return null;
        }
    }

    static JsonSchemaProperty? FindProperty(JsonSchema schema, PropertyPath path)
    {
        JsonSchemaProperty? property = null;
        foreach (var segment in path.Segments)
        {
            property = schema.GetFlattenedProperties().SingleOrDefault(candidate => candidate.Name.Equals(segment.Value, StringComparison.OrdinalIgnoreCase));
            if (property is null) return null;
            if (property.IsArray && property.Item is null) return null;
            schema = property.IsArray ? property.Item!.ActualTypeSchema : property.ActualTypeSchema;
        }
        return property;
    }

    static Type? TargetType(JsonSchemaProperty property, ITypeFormats typeFormats) =>
        string.IsNullOrEmpty(property.Format) || typeFormats.IsKnown(property.Format)
            ? property.GetTargetTypeForJsonSchemaProperty(typeFormats)
            : null;

    static string? Render(JsonElement value, JsonSchemaProperty property, ITypeFormats typeFormats)
    {
        var type = TargetType(property, typeFormats);
        if (type == typeof(string))
        {
            return value.ValueKind == JsonValueKind.String && value.GetString() is { } text && !text.Contains('\0', StringComparison.Ordinal) ? text : null;
        }
        if (type == typeof(Guid))
        {
            return value.ValueKind == JsonValueKind.String && Guid.TryParse(value.GetString(), out var guid) ? guid.ToString("D") : null;
        }
        if (type == typeof(bool))
        {
            return value.ValueKind switch
            {
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                _ => null
            };
        }
        if (type is not null)
        {
            return ProjectionFutureNumericKey.Render(value, type);
        }
        return value.ValueKind == JsonValueKind.Object && property.ActualSchema.Type.HasFlag(JsonObjectType.Object)
            ? RenderObject(value, property.ActualSchema, typeFormats)
            : null;
    }

    static string? RenderObject(JsonElement value, JsonSchema schema, ITypeFormats typeFormats)
    {
        var properties = schema.GetFlattenedPropertiesByExactName();
        var parts = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var member in value.EnumerateObject())
        {
            if (!properties.TryGetValue(member.Name, out var property) || Render(member.Value, property, typeFormats) is not { } part || !parts.TryAdd(member.Name, part))
            {
                return null;
            }
        }
        return parts.Count > 0 ? JsonSerializer.Serialize(parts) : null;
    }
}
