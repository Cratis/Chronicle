// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Dynamic;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Json;

public partial class ExpandoObjectConverter
{
    void WriteObject(Utf8JsonWriter writer, ExpandoObject expandoObject, JsonSchema schema, bool shortReadModelDates)
    {
        var expandoObjectAsDictionary = (IDictionary<string, object?>)expandoObject;
        var schemaProperties = schema.FlattenedProperties;

        writer.WriteStartObject();

        // A schema without properties preserves everything in the document.
        if (schemaProperties.Count == 0)
        {
            var additionalProperties = shortReadModelDates ? schema.AdditionalPropertiesSchema : null;
            foreach (var (key, value) in expandoObjectAsDictionary)
            {
                WriteProperty(writer, key, UnknownValueConverter.ToJsonNode(value), writeNull: false, additionalProperties);
            }
        }
        else
        {
            foreach (var property in schemaProperties)
            {
                var found = TryFindSourceValue(expandoObjectAsDictionary, property.Name, out var sourceValue);
                WriteSchemaProperty(writer, sourceValue, property, found, shortReadModelDates);
            }
        }

        writer.WriteEndObject();
    }

    void WriteSchemaProperty(Utf8JsonWriter writer, object? sourceValue, JsonSchemaProperty property, bool found, bool shortReadModelDates)
    {
        var name = property.Name;

        // Documents and collections of documents are written as they are walked; they are what a large state is made of.
        if (sourceValue is not null && IsStructured(sourceValue, property))
        {
            writer.WritePropertyName(name);
            WriteStructured(writer, sourceValue, property, shortReadModelDates);
        }
        else if (sourceValue is string text && _stringKinds.WritesStringsAsTheyAre(property))
        {
            writer.WriteString(name, shortReadModelDates ? ReadModelDateText.Shorten(text, property) ?? text : text);
        }
        else
        {
            WriteProperty(
                writer,
                name,
                ConvertToJsonNodeOrDefault(sourceValue, property, found),
                ShouldKeepNull(property, found, sourceValue is null),
                shortReadModelDates ? property : null);
        }
    }

    void WriteProperty(Utf8JsonWriter writer, string name, JsonNode? node, bool writeNull, JsonSchema? readModelSchema)
    {
        if (node is not null)
        {
            writer.WritePropertyName(name);
            WriteNode(writer, node, readModelSchema);
        }
        else if (writeNull)
        {
            writer.WriteNull(name);
        }
    }

    bool IsStructured(object value, JsonSchema schema) =>
        value is not string &&
        !schema.IsDictionary &&
        (value is ExpandoObject || (schema.Type.HasFlag(JsonObjectType.Array) && value is IEnumerable));

    void WriteStructured(Utf8JsonWriter writer, object value, JsonSchema schema, bool shortReadModelDates)
    {
        if (value is ExpandoObject expando)
        {
            var objectSchema = ConverterSchemas.ObjectSchemaOf(schema);
            if (shortReadModelDates && schema.OneOf.Count > 0)
            {
                // Keep the node converter's object shape; resolve the union only when formatting it.
                WriteNode(writer, ToJsonObject(expando, objectSchema), schema);
            }
            else
            {
                WriteObject(writer, expando, objectSchema, shortReadModelDates);
            }

            return;
        }

        writer.WriteStartArray();
        var itemSchema = schema.Item?.Reference ?? schema.Item;
        var readModelItemSchema = shortReadModelDates ? ConverterSchemas.ResolveNullable(schema).ActualTypeSchema.Item : null;
        foreach (var item in (IEnumerable)value)
        {
            WriteArrayItem(writer, item, itemSchema, readModelItemSchema);
        }

        writer.WriteEndArray();
    }

    void WriteArrayItem(Utf8JsonWriter writer, object? item, JsonSchema? itemSchema, JsonSchema? readModelItemSchema)
    {
        if (item is not null && itemSchema is not null && IsStructured(item, itemSchema))
        {
            WriteStructured(writer, item, itemSchema, readModelItemSchema is not null);
        }
        else if (item is string text && itemSchema is not null && _stringKinds.WritesStringsAsTheyAre(itemSchema))
        {
            writer.WriteStringValue(readModelItemSchema is not null ? ReadModelDateText.Shorten(text, readModelItemSchema) ?? text : text);
        }
        else
        {
            var node = itemSchema is not null ? ConvertToJsonNode(item, itemSchema) : UnknownValueConverter.ToJsonNode(item);
            WriteNode(writer, node, readModelItemSchema);
        }
    }

    /// <summary>
    /// Writes an already converted node, applying any read model formats without copying the tree.
    /// </summary>
    /// <param name="writer">The destination writer.</param>
    /// <param name="node">The converted node.</param>
    /// <param name="readModelSchema">The schema for formatting, or null to write the node unchanged.</param>
    void WriteNode(Utf8JsonWriter writer, JsonNode? node, JsonSchema? readModelSchema)
    {
        if (node is null)
        {
            writer.WriteNullValue();
        }
        else if (readModelSchema is null)
        {
            node.WriteTo(writer, SerializerOptions);
        }
        else
        {
            WriteReadModelNode(writer, node, readModelSchema);
        }
    }

    void WriteReadModelNode(Utf8JsonWriter writer, JsonNode node, JsonSchema schema)
    {
        var actual = ConverterSchemas.ResolveNullable(schema).ActualTypeSchema;
        switch (node)
        {
            case JsonValue value when ReadModelDateText.Shorten(value, schema) is { } text:
                writer.WriteStringValue(text);
                return;
            case JsonObject document:
                writer.WriteStartObject();
                var properties = actual.GetFlattenedPropertiesByExactName();
                var additionalProperties = actual.AdditionalPropertiesSchema;
                foreach (var (name, value) in document)
                {
                    writer.WritePropertyName(name);
                    WriteNode(writer, value, properties.TryGetValue(name, out var property) ? property : additionalProperties);
                }

                writer.WriteEndObject();
                return;
            case JsonArray array when actual.Item is { } item:
                writer.WriteStartArray();
                foreach (var value in array)
                {
                    WriteNode(writer, value, item);
                }

                writer.WriteEndArray();
                return;
            default:
                node.WriteTo(writer, SerializerOptions);
                return;
        }
    }
}
