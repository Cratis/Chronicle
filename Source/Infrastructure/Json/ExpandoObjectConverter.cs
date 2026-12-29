// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Schemas;
using Cratis.DependencyInjection;
using Cratis.Json;

namespace Cratis.Chronicle.Json;

/// <summary>
/// Represents an implementation of <see cref="IExpandoObjectConverter"/>.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="ExpandoObjectConverter"/> class.
/// </remarks>
/// <param name="typeFormats"><see cref="ITypeFormats"/> for mapping type formats in a schema.</param>
[Singleton]
public partial class ExpandoObjectConverter(ITypeFormats typeFormats) : IExpandoObjectConverter
{
    readonly JsonSerializerOptions? _jsonSerializerOptions;
    readonly bool _enumerationsAsValues;
    readonly StringConversionKinds _stringKinds = new(typeFormats);
    ExpandoObjectConverter? _writingEnumerationValues;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExpandoObjectConverter"/> class with provider-specific serializer options.
    /// </summary>
    /// <param name="typeFormats"><see cref="ITypeFormats"/> for mapping type formats in a schema.</param>
    /// <param name="jsonSerializerOptions">The options to use for formatted values.</param>
    public ExpandoObjectConverter(ITypeFormats typeFormats, JsonSerializerOptions jsonSerializerOptions)
        : this(typeFormats)
    {
        _jsonSerializerOptions = jsonSerializerOptions;
    }

    ExpandoObjectConverter(ITypeFormats typeFormats, JsonSerializerOptions? jsonSerializerOptions, bool enumerationsAsValues)
        : this(typeFormats)
    {
        _jsonSerializerOptions = jsonSerializerOptions;
        _enumerationsAsValues = enumerationsAsValues;
    }

    enum PropertyPresence
    {
        Missing = 0,
        Null = 1,
        Value = 2
    }

    JsonSerializerOptions SerializerOptions => _jsonSerializerOptions ?? Globals.JsonSerializerOptions;

    /// <inheritdoc/>
    public JsonObject ToJsonObjectWithEnumerationValues(ExpandoObject expandoObject, JsonSchema schema) =>
        (_enumerationsAsValues ? this : _writingEnumerationValues ??= new(typeFormats, _jsonSerializerOptions, true)).ToJsonObject(expandoObject, schema);

    /// <inheritdoc/>
    public JsonObject ToJsonObject(ExpandoObject expandoObject, JsonSchema schema)
    {
        var jsonObject = new JsonObject();
        var expandoObjectAsDictionary = (IDictionary<string, object?>)expandoObject;
        var schemaProperties = schema.FlattenedProperties;

        // When schema has no properties (e.g. a placeholder empty schema), fall back to
        // unknown-type conversion so that all data in the expando object is preserved.
        if (schemaProperties.Count == 0)
        {
            foreach (var (key, value) in expandoObjectAsDictionary)
            {
                var node = UnknownValueConverter.ToJsonNode(value);
                if (node is not null)
                {
                    jsonObject[key] = node;
                }
            }

            return jsonObject;
        }

        foreach (var property in schemaProperties)
        {
            var found = TryFindSourceValue(expandoObjectAsDictionary, property.Name, out var sourceValue);
            var node = ConvertToJsonNodeOrDefault(sourceValue, property, found);
            if (node is not null || ShouldKeepNull(property, found, sourceValue))
            {
                jsonObject[property.Name] = node;
            }
        }

        return jsonObject;
    }

    /// <inheritdoc/>
    public ExpandoObject ToExpandoObject(JsonObject document, JsonSchema schema)
    {
        var expandoObject = new ExpandoObject();
        var expandoObjectAsDictionary = (IDictionary<string, object?>)expandoObject;
        var schemaProperties = schema.FlattenedProperties;

        // When schema has no properties (e.g. a placeholder empty schema), fall back to
        // unknown-type conversion so that all data in the document is preserved.
        if (schemaProperties.Count == 0)
        {
            foreach (var (name, sourceValue) in document)
            {
                if (sourceValue is not null)
                {
                    expandoObjectAsDictionary[name] = UnknownValueConverter.ToClrType(sourceValue);
                }
            }

            return expandoObject;
        }

        foreach (var property in schemaProperties)
        {
            var found = TryFindSourceNode(document, property.Name, out var sourceValue);
            var presence = GetPresence(found, sourceValue is null);
            SetReadProperty(expandoObjectAsDictionary, property, presence, ConvertFromJsonNode(sourceValue, property));
        }

        return expandoObject;
    }

    /// <inheritdoc/>
    public void WriteJson(Utf8JsonWriter writer, ExpandoObject expandoObject, JsonSchema schema) => WriteJson(writer, expandoObject, schema, shortReadModelDates: false);

    /// <summary>
    /// Writes the same JSON as <see cref="ToJsonObject"/>, with optional short date and time text for client read models.
    /// </summary>
    /// <param name="writer">The writer to use.</param>
    /// <param name="expandoObject">The object to write.</param>
    /// <param name="schema">The schema describing the object.</param>
    /// <param name="shortReadModelDates">Whether to shorten the released date and time text without changing other formats.</param>
    public void WriteJson(Utf8JsonWriter writer, ExpandoObject expandoObject, JsonSchema schema, bool shortReadModelDates) =>
        WriteObject(writer, expandoObject, schema, shortReadModelDates);

    /// <inheritdoc/>
    public ExpandoObject ToExpandoObject(ReadOnlyMemory<byte> utf8Json, JsonSchema schema)
    {
        var reader = new Utf8JsonReader(utf8Json.Span);
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("The JSON of a read model state must be an object.");
        }

        return ReadObject(ref reader, schema);
    }

    /// <summary>
    /// Finds the value of a property, preferring an exact-case match and falling back to a case-insensitive match.
    /// The source may carry both casings of the same name (e.g. both <c language="csharp">Id</c> and <c language="csharp">id</c>).
    /// </summary>
    /// <typeparam name="T">The type of the source value.</typeparam>
    /// <param name="source">The source as a dictionary.</param>
    /// <param name="name">The name of the property.</param>
    /// <param name="sourceValue">The value, including an explicit null.</param>
    /// <returns>Whether the property is present.</returns>
    static bool TryFindSourceValue<T>(IDictionary<string, T> source, string name, out T? sourceValue)
    {
        if (source.TryGetValue(name, out sourceValue))
        {
            return true;
        }

        foreach (var candidate in source)
        {
            if (candidate.Key.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                sourceValue = candidate.Value;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Finds the node of a property in a JSON document. A non-null value wins over an explicit null, so an exact-case
    /// null falls back to a case-insensitive value, as the migration chain selects it. A property whose only
    /// occurrences are null is present with a null value.
    /// </summary>
    /// <param name="document">The JSON document.</param>
    /// <param name="name">The name of the property.</param>
    /// <param name="sourceValue">The selected node, or null when only explicit nulls are present.</param>
    /// <returns>Whether the property is present.</returns>
    static bool TryFindSourceNode(JsonObject document, string name, out JsonNode? sourceValue)
    {
        var found = document.TryGetPropertyValue(name, out sourceValue);
        if (sourceValue is not null)
        {
            return true;
        }

        foreach (var candidate in document)
        {
            if (candidate.Key.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                found = true;
                if (candidate.Value is not null)
                {
                    sourceValue = candidate.Value;
                    return true;
                }
            }
        }

        return found;
    }

    static PropertyPresence GetPresence(bool found, bool isNull)
    {
        if (!found)
        {
            return PropertyPresence.Missing;
        }

        return isNull ? PropertyPresence.Null : PropertyPresence.Value;
    }

    bool ShouldKeepNull(JsonSchemaProperty property, bool found, object? value) =>
        found && (IsTextForTypedScalar(property, value) || (value is null && property.IsNullable()));

    bool IsTextForTypedScalar(JsonSchemaProperty property, object? value) =>
        value is string && property.GetTargetTypeForJsonSchemaProperty(typeFormats) is { } type && type != typeof(string);

    void SetReadProperty(IDictionary<string, object?> target, JsonSchemaProperty property, PropertyPresence presence, object? converted)
    {
        if (presence == PropertyPresence.Null && property.IsNullable())
        {
            target[property.Name] = null;
            return;
        }

        // A missing property that declares a default stays missing: the kernel fills it when an event is released
        // to a reader, so neither an append nor a storage read writes or invents a value for it.
        if (presence == PropertyPresence.Missing && property.DeclaresDefault())
        {
            return;
        }

        // Protection operates on values that were actually supplied. Never introduce a plaintext
        // fallback after that pass.
        var value = converted;
        if (value is null && !property.HasSchemaMetadata())
        {
            value = property.GetTypeDefaultValue(typeFormats);
        }

        if (value is not null)
        {
            target[property.Name] = value;
        }
    }

    JsonNode? ConvertToJsonNodeOrDefault(object? sourceValue, JsonSchemaProperty property, bool found)
    {
        var node = ConvertToJsonNode(sourceValue, property);
        if (node is not null || (found && IsTextForTypedScalar(property, sourceValue)) || property.HasSchemaMetadata() || (!found && property.DeclaresDefault()))
        {
            return node;
        }

        var defaultValue = property.GetTypeDefaultValue(typeFormats);
        return defaultValue is not null ? ConvertToJsonNode(defaultValue, property) : null;
    }
}
