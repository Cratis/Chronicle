// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Dynamic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Confidentiality;
using Cratis.Chronicle.Json;

namespace Cratis.Chronicle.Schemas;

/// <summary>
/// Supplies readable placeholders at client exits only. In-kernel reactors, reducers and projections keep the original release values.
/// </summary>
internal static class ReleasedClientValues
{
    static readonly ConditionalWeakTable<JsonSchema, StrongBox<bool>> _hasReadModelDates = [];

    /// <summary>
    /// Replaces erased placeholders and writes date and time values as short text in read model answers.
    /// </summary>
    /// <param name="value">The released read model JSON.</param>
    /// <param name="schema">The read model schema.</param>
    /// <returns>The client JSON, or the original instance when no values changed.</returns>
    internal static JsonObject NormalizeReadModel(JsonObject value, JsonSchema schema)
    {
        var normalized = Normalize(value, schema);
        return HasReadModelDates(schema) ? (JsonObject)FormatReadModelValue(normalized, schema)! : normalized;
    }

    /// <summary>
    /// Checks whether a read model schema declares a date or time anywhere in its JSON structure.
    /// </summary>
    /// <param name="schema">The read model schema.</param>
    /// <returns>Whether to format date or time values before serialization.</returns>
    internal static bool HasReadModelDates(JsonSchema schema) =>
        _hasReadModelDates.GetValue(schema, schema => new(HasReadModelDates(schema, []))).Value;

    /// <summary>
    /// Replaces blanked values with placeholders the client can read.
    /// </summary>
    /// <param name="value">The released content.</param>
    /// <param name="schema">The schema with the protection marks.</param>
    /// <returns>The content with placeholders, or the same instance when the schema has no protected values.</returns>
    internal static ExpandoObject Normalize(ExpandoObject value, JsonSchema schema) =>
        schema.HasSchemaMetadata() ? (ExpandoObject)NormalizeValue(value, schema, false)! : value;

    /// <summary>
    /// Replaces blanked values with placeholders the client can read.
    /// </summary>
    /// <param name="value">The released content.</param>
    /// <param name="schema">The schema with the protection marks.</param>
    /// <returns>The content with placeholders, or the same instance when the schema has no protected values.</returns>
    internal static JsonObject Normalize(JsonObject value, JsonSchema schema) =>
        schema.HasSchemaMetadata() ? (JsonObject)NormalizeValue(value, schema, false)! : value;

    /// <summary>
    /// Converts released JSON to content with placeholders the client can read.
    /// </summary>
    /// <param name="released">The released JSON.</param>
    /// <param name="schema">The schema with the protection marks.</param>
    /// <param name="converter">The content converter.</param>
    /// <returns>The converted content.</returns>
    internal static ExpandoObject ToClientContent(JsonObject released, JsonSchema schema, IExpandoObjectConverter converter)
    {
        var normalized = Normalize(released, schema);
        var content = converter.ToExpandoObject(normalized, schema);
        if (!ReferenceEquals(normalized, released))
        {
            PreservePlaceholders(released, normalized, content);
        }

        return content;
    }

    /// <summary>
    /// Serializes released content with placeholders the client can read.
    /// </summary>
    /// <param name="value">The released content.</param>
    /// <param name="schema">The schema with the protection marks.</param>
    /// <returns>The JSON text.</returns>
    internal static string Serialize(ExpandoObject value, JsonSchema schema) =>
        JsonSerializer.Serialize(Normalize(value, schema));

    static void PreservePlaceholders(JsonNode? before, JsonNode? after, object? target)
    {
        // Conversion can omit an explicit null for a non-nullable reference, or read a zero string as a CLR value.
        // Restore only the changed wire values; other fields retain the converter's existing representation.
        if (before is JsonObject original && after is JsonObject normalized && target is IDictionary<string, object?> properties)
        {
            foreach (var (key, value) in original)
            {
                var updated = normalized[key];
                if (TryGetChangedPlaceholder(value, updated, out var placeholder))
                {
                    properties[key] = placeholder;
                }
                else if (properties.TryGetValue(key, out var child))
                {
                    PreservePlaceholders(value, updated, child);
                }
            }
        }
        else if (before is JsonArray originalArray && after is JsonArray normalizedArray && target is IList list)
        {
            for (var index = 0; index < list.Count; index++)
            {
                if (TryGetChangedPlaceholder(originalArray[index], normalizedArray[index], out var placeholder))
                {
                    list[index] = placeholder;
                }
                else
                {
                    PreservePlaceholders(originalArray[index], normalizedArray[index], list[index]);
                }
            }
        }
    }

    static bool TryGetChangedPlaceholder(JsonNode? original, JsonNode? normalized, out string? value)
    {
        value = null;
        return original is not null && (normalized is null ||
            (IsEmptyString(original) && normalized is JsonValue node && node.TryGetValue(out value) && value is not null && value.Length != 0));
    }

    static bool HasReadModelDates(JsonSchema schema, HashSet<(Uri Resource, JsonObject Root, string Origin)> visited)
    {
        if (ReadModelDateType(schema) is not null) return true;
        var actual = ConverterSchemas.ResolveNullable(schema).ActualTypeSchema;
        return visited.Add(actual.DeclarationIdentity) &&
            ((actual.Item is { } item && HasReadModelDates(item, visited)) ||
             (actual.AdditionalPropertiesSchema is { } additional && HasReadModelDates(additional, visited)) ||
             actual.GetFlattenedProperties().Any(property => HasReadModelDates(property, visited)));
    }

    static Type? ReadModelDateType(JsonSchema schema) =>
        (schema.Format ?? ConverterSchemas.FormatOf(ConverterSchemas.ResolveNullable(schema)))?.TrimEnd('?') switch
        {
            "date" => typeof(DateOnly),
            "time" => typeof(TimeOnly),
            _ => null
        };

    static JsonNode? FormatReadModelValue(JsonNode? value, JsonSchema schema)
    {
        var actual = ConverterSchemas.ResolveNullable(schema).ActualTypeSchema;
        return value switch
        {
            JsonObject json => NormalizeObject(json, actual, false, readModelDates: true),
            JsonArray array when actual.Item is { } item => NormalizeArray(array, item, false, readModelDates: true),
            JsonValue scalar when ReadModelDateType(schema) is { } target => FormatReadModelDate(scalar, target),
            _ => value
        };
    }

    static JsonValue FormatReadModelDate(JsonValue value, Type target)
    {
        var text = value.TryGetValue<string>(out var released) ? released : null;
        if (text is null && value.TryGetValue<DateTime>(out var dateTime))
        {
            text = dateTime.ToString("O", CultureInfo.InvariantCulture);
        }

        return text is not null && SchemaScalarConverter.FromReleasedDateText(text, target) is { } typed
            ? JsonValue.Create(JsonSerializer.SerializeToElement(typed))!
            : value;
    }

    static object? NormalizeValue(object? value, JsonSchema schema, bool inherited, bool readModelDates = false)
    {
        if (readModelDates) return FormatReadModelValue((JsonNode?)value, schema);
        if (value is null) return null;
        var actual = schema.ActualTypeSchema;
        var protectedValue = inherited || IsProtected(schema) || (!ReferenceEquals(schema, actual) && IsProtected(actual));
        if (protectedValue && IsEmptyObject(value) && (schema.DescribesGeospatialValue() || actual.DescribesGeospatialValue())) return null;
        if (protectedValue && IsEmptyString(value) && TryPlaceholder(schema, actual, out var placeholder)) return placeholder;

        return value switch
        {
            JsonObject json => NormalizeObject(json, actual, protectedValue),
            IDictionary<string, object?> dictionary => NormalizeObject(dictionary, actual, protectedValue),
            JsonArray array when actual.Item is { } item => NormalizeArray(array, item, protectedValue),
            IList list when value is not byte[] && actual.Item is { } item => NormalizeList(list, item, protectedValue),
            _ => value
        };
    }

    static bool IsProtected(JsonSchema schema) =>
        schema.GetSchemaMetadata(SchemaMetadataCategory.Compliance).Any(entry => entry.metadataType == ComplianceMetadataType.PII.Value) ||
        schema.GetSchemaMetadata(SchemaMetadataCategory.Security).Any(entry =>
            entry.metadataType == SecurityMetadataType.EncryptedSubject.Value ||
            entry.metadataType == SecurityMetadataType.EncryptedNamespace.Value ||
            entry.metadataType == SecurityMetadataType.EncryptedGlobal.Value);

    static bool IsEmptyObject(object value) => value is JsonObject { Count: 0 } or IDictionary<string, object?> { Count: 0 };

    static bool IsEmptyString(object value) => value is "" || (value is JsonValue node && node.TryGetValue<string>(out var text) && text is "");

    static bool TryPlaceholder(JsonSchema schema, JsonSchema actual, out string? replacement)
    {
        var format = schema.Format ?? actual.Format ?? string.Empty;
        replacement = format.TrimEnd('?').ToLowerInvariant() switch
        {
            "guid" or "uuid" => "00000000-0000-0000-0000-000000000000",
            "date-time" => "0001-01-01T00:00:00",
            "date-time-offset" => "0001-01-01T00:00:00+00:00",
            "date" => "0001-01-01",
            "time" => "00:00:00.0000000",
            "duration" => "00:00:00",
            _ => null
        };
        if (replacement is null) return string.Equals(format.TrimEnd('?'), "uri", StringComparison.OrdinalIgnoreCase);
        if (format.EndsWith('?') || schema.Type.HasFlag(JsonObjectType.Null) || actual.Type.HasFlag(JsonObjectType.Null)) replacement = null;
        return true;
    }

    static JsonSchema? Member(JsonSchema schema, string name) =>
        schema.GetFlattenedPropertiesByExactName().TryGetValue(name, out var property) ? property : schema.AdditionalPropertiesSchema;

    static JsonObject NormalizeObject(JsonObject value, JsonSchema schema, bool inherited, bool readModelDates = false)
    {
        JsonObject? copy = null;
        foreach (var (name, child) in value)
        {
            if (Member(schema, name) is not { } member) continue;
            var updated = NormalizeValue(child, member, inherited, readModelDates);
            if (ReferenceEquals(updated, child)) continue;
            copy ??= (JsonObject)value.DeepClone();
            copy[name] = AsNode(updated);
        }

        return copy ?? value;
    }

    static IDictionary<string, object?> NormalizeObject(IDictionary<string, object?> value, JsonSchema schema, bool inherited)
    {
        IDictionary<string, object?>? copy = null;
        foreach (var (name, child) in value)
        {
            if (Member(schema, name) is not { } member) continue;
            var updated = NormalizeValue(child, member, inherited);
            if (ReferenceEquals(updated, child)) continue;
            if (copy is null)
            {
                copy = new ExpandoObject();
                foreach (var original in value) copy.Add(original);
            }

            copy[name] = updated;
        }

        return copy ?? value;
    }

    static JsonArray NormalizeArray(JsonArray value, JsonSchema item, bool inherited, bool readModelDates = false)
    {
        JsonArray? copy = null;
        for (var index = 0; index < value.Count; index++)
        {
            var updated = NormalizeValue(value[index], item, inherited, readModelDates);
            if (ReferenceEquals(updated, value[index])) continue;
            copy ??= (JsonArray)value.DeepClone();
            copy[index] = AsNode(updated);
        }

        return copy ?? value;
    }

    static IList NormalizeList(IList value, JsonSchema item, bool inherited)
    {
        object?[]? copy = null;
        for (var index = 0; index < value.Count; index++)
        {
            var child = value[index];
            var updated = NormalizeValue(child, item, inherited);
            if (ReferenceEquals(updated, child)) continue;
            copy ??= value.Cast<object?>().ToArray();
            copy[index] = updated;
        }

        return copy ?? value;
    }

    static JsonNode? AsNode(object? value) => value is JsonNode node ? node : JsonValue.Create((string?)value);
}
