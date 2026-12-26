// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Dynamic;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Reflection;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Represents an implementation of <see cref="IExpandoObjectConverter"/>.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="ExpandoObjectConverter"/> class.
/// </remarks>
/// <param name="typeFormats"><see cref="ITypeFormats"/> for mapping type formats in a schema.</param>
public class ExpandoObjectConverter(ITypeFormats typeFormats) : IExpandoObjectConverter
{
    readonly TimeOfDayFormat _timeOfDayFormat;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExpandoObjectConverter"/> class writing times of day in a given format.
    /// </summary>
    /// <param name="typeFormats"><see cref="ITypeFormats"/> for mapping type formats in a schema.</param>
    /// <param name="timeOfDayFormat">The <see cref="TimeOfDayFormat"/> to write times of day in, which is for read models only, never event content.</param>
    /// <remarks>
    /// Not public, because the container would choose it over the primary constructor and cannot create the format.
    /// </remarks>
    internal ExpandoObjectConverter(ITypeFormats typeFormats, TimeOfDayFormat timeOfDayFormat)
        : this(typeFormats) => _timeOfDayFormat = timeOfDayFormat;

    /// <inheritdoc/>
    public BsonDocument ToBsonDocument(ExpandoObject expandoObject, JsonSchema schema)
    {
        var document = new BsonDocument();
        var schemaPropertiesByName = schema.GetFlattenedPropertiesByExactName();
        foreach (var keyValue in expandoObject as IDictionary<string, object?>)
        {
            BsonValue value;

            var name = keyValue.Key;
            if (!schemaPropertiesByName.TryGetValue(name, out var schemaProperty) && name == "id")
            {
                schemaPropertiesByName.TryGetValue("Id", out schemaProperty);
            }

            if (schemaProperty is null)
            {
                value = ConvertUnknownSchemaTypeToBsonValue(keyValue.Value);
            }
            else
            {
                value = ConvertToBsonValue(keyValue.Value, schemaProperty);
            }

            name = GetNameForPropertyInBsonDocument(name);
            document[name] = value;
        }

        return document;
    }

    /// <inheritdoc/>
    public ExpandoObject ToExpandoObject(BsonDocument document, JsonSchema schema)
    {
        var expandoObject = new ExpandoObject();
        var expandoObjectAsDictionary = expandoObject as IDictionary<string, object?>;
        var schemaPropertiesByName = schema.GetFlattenedPropertiesByExactName();

        foreach (var element in document.Elements)
        {
            if (IsShadowedByMongoDBKey(document, element)) continue;

            object? value;
            var name = GetNameForPropertyInExpandoObject(element);

            if (!schemaPropertiesByName.TryGetValue(name, out var schemaProperty) && name == "id")
            {
                // Preserve the existing id, then Id precedence before considering other identifier spellings.
                schemaProperty = schemaPropertiesByName.GetValueOrDefault("Id")
                    ?? schemaPropertiesByName.Values.FirstOrDefault(property => property.Name.Equals("id", StringComparison.OrdinalIgnoreCase));

                // Without a schema identifier, keep MongoDB's own name to distinguish the primary key.
                name = schemaProperty?.Name ?? element.Name;
            }

            if (schemaProperty is null)
            {
                value = ConvertUnknownSchemaTypeToClrType(element.Value);
            }
            else
            {
                value = ConvertFromBsonValue(element.Value, schemaProperty);
            }

            if (value is not null)
            {
                expandoObjectAsDictionary[name] = value;
            }
        }

        return expandoObject;
    }

    /// <summary>
    /// Gets whether the schema marks its value as protected. Asked for every string value converted, so the
    /// memoized recursive answer is consulted first: when it is no, there is nothing at this level either.
    /// </summary>
    /// <param name="schema">The <see cref="JsonSchema"/> of the value.</param>
    /// <returns>True when the value is protected.</returns>
    static bool HasProtectedValueMetadata(JsonSchema schema) =>
        (schema.HasComplianceMetadata() && schema.GetComplianceMetadata().Any()) ||
        (schema.HasSecurityMetadata() && schema.GetSecurityMetadata().Any());

    BsonValue ConvertToBsonValue(object? value, JsonSchema schemaProperty)
    {
        // Compliance handlers replace protected scalar values with opaque strings while the registered schema
        // intentionally remains the schema of the plaintext event. Persist the ciphertext as-is rather than
        // coercing it through the plaintext scalar type.
        if (value is string compliantValue && HasProtectedValueMetadata(schemaProperty))
        {
            return new BsonString(compliantValue);
        }

        if (schemaProperty.IsDictionary)
        {
            return ConvertUnknownSchemaTypeToBsonValue(value);
        }

        if (value is ExpandoObject expando)
        {
            return ToBsonDocument(
                expando,
                schemaProperty.IsArray ? schemaProperty.Item!.Reference ?? schemaProperty.Item : schemaProperty.ActualTypeSchema);
        }

        // A coarse [PII] value on a whole list/array is blob-encrypted to a single ciphertext string,
        // even though the schema type stays Array. Persist it as that scalar string rather than letting
        // the array branch below treat the string as an enumerable of characters — which would shred the
        // ciphertext into per-character elements and break the encrypt -> store -> read -> release round trip.
        if (value is string ciphertext && schemaProperty.Type.HasFlag(JsonObjectType.Array))
        {
            return new BsonString(ciphertext);
        }

        if (schemaProperty.Type.HasFlag(JsonObjectType.Array) && value is IEnumerable enumerable)
        {
            var items = new List<BsonValue>();
            foreach (var item in enumerable)
            {
                items.Add(ConvertToBsonValue(item, schemaProperty.Item!.Reference ?? schemaProperty.Item));
            }
            return new BsonArray(items);
        }

        if (typeFormats.IsKnown(schemaProperty.Format!))
        {
            return ConvertToBsonValueBasedOnSchemaType(value, schemaProperty);
        }

        return value.ToBsonValueBasedOnSchemaPropertyType(schemaProperty, _timeOfDayFormat);
    }

    object? ConvertFromBsonValue(BsonValue bsonValue, JsonSchema schemaProperty)
    {
        if (bsonValue is BsonNull)
        {
            return null;
        }

        if (bsonValue is BsonString compliantValue && HasProtectedValueMetadata(schemaProperty))
        {
            return compliantValue.Value;
        }

        schemaProperty = schemaProperty.IsArray ? schemaProperty.Item!.Reference ?? schemaProperty.Item : schemaProperty.ActualTypeSchema;

        // A complex BSON value carrying a complex known format identifies a typed CLR value (e.g. a
        // geospatial type). Materialize it as the typed value rather than a generic nested structure.
        // Scalar formats (and arrays of scalars) are left to the normal conversion paths below.
        if (bsonValue is BsonDocument or BsonArray && typeFormats.IsComplexFormat(schemaProperty.Format))
        {
            return bsonValue.ToTargetType(typeFormats.GetTypeForFormat(schemaProperty.Format!));
        }

        if (bsonValue is BsonDocument childDocument)
        {
            if (schemaProperty.IsDictionary)
            {
                return ToDictionary(childDocument);
            }

            return ToExpandoObject(
                childDocument,
                schemaProperty);
        }

        if (bsonValue is BsonArray array)
        {
            var items = new object?[array.Count];
            for (var i = 0; i < items.Length; i++)
            {
                items[i] = ConvertFromBsonValue(array[i], schemaProperty);
            }

            return items;
        }

        if (typeFormats.IsKnown(schemaProperty.Format!))
        {
            return bsonValue.ToTargetType(typeFormats.GetTypeForFormat(schemaProperty.Format!));
        }

        var result = ConvertBsonValueFromUnknownFormat(bsonValue, schemaProperty);
        return result ?? ConvertUnknownSchemaTypeToClrType(bsonValue);
    }

    Dictionary<object, object> ToDictionary(BsonDocument childDocument)
    {
        var dictionary = new Dictionary<object, object>();
        foreach (var element in childDocument.Elements)
        {
            dictionary[element.Name] = ConvertUnknownSchemaTypeToClrType(element.Value)!;
        }
        return dictionary;
    }

    BsonValue ConvertUnknownSchemaTypeToBsonValue(object? value)
    {
        if (value is ExpandoObject expandoObject)
        {
            var expandoObjectAsDictionary = expandoObject as IDictionary<string, object>;
            var document = new BsonDocument();

            foreach (var kvp in expandoObjectAsDictionary)
            {
                document[GetNameForPropertyInBsonDocument(kvp.Key)] = ConvertUnknownSchemaTypeToBsonValue(kvp.Value);
            }

            return document;
        }

        var bsonValue = value.ToBsonValue(_timeOfDayFormat);
        if (bsonValue != BsonNull.Value)
        {
            return bsonValue;
        }

        if (value?.GetType().IsDictionary() == true)
        {
            return value.ToBsonValue(_timeOfDayFormat);
        }

        if (value is IEnumerable enumerable)
        {
            var array = new BsonArray();

            foreach (var item in enumerable)
            {
                array.Add(ConvertUnknownSchemaTypeToBsonValue(item));
            }

            return array;
        }

        return BsonNull.Value;
    }

    object? ConvertUnknownSchemaTypeToClrType(BsonValue value)
    {
        if (value is BsonDocument document)
        {
            var expandoObject = new ExpandoObject();
            var expandoObjectAsDictionary = expandoObject as IDictionary<string, object>;
            foreach (var element in document.Elements)
            {
                if (IsShadowedByMongoDBKey(document, element)) continue;
                expandoObjectAsDictionary[GetNameForPropertyInExpandoObject(element)] = ConvertUnknownSchemaTypeToClrType(element.Value)!;
            }
            return expandoObject;
        }

        if (value is BsonArray array)
        {
            var items = new object?[array.Count];
            for (var i = 0; i < items.Length; i++)
            {
                items[i] = ConvertUnknownSchemaTypeToClrType(array[i]);
            }

            return items;
        }

        switch (value.BsonType)
        {
            case BsonType.Double:
                return value.AsDouble;
            case BsonType.String:
                if (Guid.TryParse(value.AsString, out var guid))
                {
                    return guid;
                }
                return value.AsString;
            case BsonType.ObjectId:
                return value.AsObjectId;
            case BsonType.Boolean:
                return value.AsBoolean;
            case BsonType.DateTime:
                return value.ToUniversalTime();
            case BsonType.Int32:
                return value.AsInt32;
            case BsonType.Int64:
                return value.AsInt64;
            case BsonType.Decimal128:
                var decimalValue = value.AsDecimal;
                return decimalValue >= 0 && decimalValue <= ulong.MaxValue && decimal.Truncate(decimalValue) == decimalValue
                    ? (object)(ulong)decimalValue
                    : decimalValue;
        }

        return null;
    }

    object? ConvertBsonValueFromUnknownFormat(BsonValue value, JsonSchema schemaProperty)
    {
        var type = (schemaProperty.Type == JsonObjectType.None && schemaProperty.HasReference)
                ? (schemaProperty.Reference?.Type ?? JsonObjectType.None)
                : schemaProperty.Type;

        if (type.HasFlag(JsonObjectType.Null))
        {
            type ^= JsonObjectType.Null;
        }

        switch (type)
        {
            case JsonObjectType.String:
                return schemaProperty.Format == "guid"
                        ? Guid.Parse(value.ToString()!)
                        : value.ToString();

            case JsonObjectType.Boolean:
                return value.ToBoolean();

            case JsonObjectType.Integer:
                if (value.BsonType == BsonType.Decimal128)
                    return value.ToInt64();
                return value.ToInt32();

            case JsonObjectType.Number:
                return value is BsonDecimal128 ? value.ToDecimal() : value.ToDouble();
        }

        return null!;
    }

    BsonValue ConvertToBsonValueBasedOnSchemaType(object? input, JsonSchema schemaProperty)
    {
        var targetType = typeFormats.GetTypeForFormat(schemaProperty.Format!);
        return input.ToBsonValue(_timeOfDayFormat, targetType);
    }

    string GetNameForPropertyInExpandoObject(BsonElement element)
    {
        var name = element.Name;
        if (name == "_id")
        {
            name = "id";
        }
        return name;
    }

    string GetNameForPropertyInBsonDocument(string name) => name.ToMongoDBPropertyName();

    /// <summary>
    /// Gets whether an authored "id" gives way to "_id" in the same document. Both become the same member, so a document holding
    /// both (only a hand-made or corrupted one does) keeps "_id", the field every write path and filter treats as the identifier,
    /// whichever comes first.
    /// </summary>
    /// <param name="document">The document holding the element.</param>
    /// <param name="element">The element.</param>
    /// <returns>True when the element is skipped.</returns>
    bool IsShadowedByMongoDBKey(BsonDocument document, BsonElement element) =>
        element.Name == "id" && document.Contains("_id");
}
