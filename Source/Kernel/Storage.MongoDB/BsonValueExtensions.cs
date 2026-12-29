// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Globalization;
using Cratis.Arc.MongoDB;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Geospatial;
using Cratis.Reflection;
using Cratis.Types;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Extension methods for working with <see cref="BsonValue"/>.
/// </summary>
public static class BsonValueExtensions
{
    /// <summary>
    /// The only text form a <see cref="TimeOnly"/> is written as or read from, as a <see cref="TimeSpan"/> format.
    /// </summary>
    const string TimeOnlyTextFormat = @"hh\:mm\:ss\.fffffff";

    /// <summary>
    /// Convert a CLR value to the correct <see cref="BsonValue"/>.
    /// </summary>
    /// <param name="input">Input value to convert from.</param>
    /// <param name="targetType">Optional target type.</param>
    /// <returns>Converted <see cref="BsonValue"/>.</returns>
    public static BsonValue ToBsonValue(this object? input, Type? targetType = default) =>
        input.ToBsonValue(TimeOfDayFormat.Date, targetType);

    /// <summary>
    /// Convert a <see cref="BsonValue"/> to a specific target type.
    /// </summary>
    /// <param name="value"><see cref="BsonValue"/> to convert.</param>
    /// <param name="targetType">The target type to convert to.</param>
    /// <returns>Converted value.</returns>
    /// <exception cref="InvalidOperationException">When the BSON structure does not match expectations for the target type.</exception>
    public static object? ToTargetType(this BsonValue value, Type targetType)
    {
        if (value is BsonNull && TryConvertNullPrimitive(targetType, out var result))
        {
            return result;
        }

        if (TryConvertPrimitive(value, targetType, out result))
        {
            return result;
        }

        if (targetType == typeof(Guid))
        {
            if (value is BsonNull)
            {
                return Guid.Empty;
            }

            if (value is BsonString bsonString)
            {
                return Guid.Parse(bsonString.ToString());
            }

            if (value is BsonBinaryData bsonBinaryData)
            {
                return bsonBinaryData.ToGuid(GuidRepresentation.Standard);
            }
        }

        if (targetType == typeof(byte[]))
        {
            if (value is BsonNull)
            {
                return Array.Empty<byte>();
            }

            if (value is BsonBinaryData bsonBinaryDataValue)
            {
                return bsonBinaryDataValue.Bytes;
            }
        }

        if (targetType == typeof(DateTimeOffset))
        {
            if (value is BsonDateTime bsonDateTime)
            {
                return DateTimeOffset.FromUnixTimeMilliseconds(bsonDateTime.MillisecondsSinceEpoch);
            }

            if (value is BsonString bsonString)
            {
                return DateTimeOffset.ParseExact(bsonString.ToString(), DateTimeOffsetSupportingBsonDateTimeSerializer.StringSerializationFormat, DateTimeFormatInfo.InvariantInfo);
            }
        }

        if (targetType == typeof(DateOnly) && value is BsonDateTime bsonDateOnly)
        {
            var dateTime = bsonDateOnly.ToUniversalTime();
            return new DateOnly(dateTime.Year, dateTime.Month, dateTime.Day);
        }

        if (targetType == typeof(TimeOnly) && value is BsonDateTime bsonTimeOnly)
        {
            var dateTime = bsonTimeOnly.ToUniversalTime();
            return new TimeOnly(dateTime.Hour, dateTime.Minute, dateTime.Second, dateTime.Millisecond);
        }

        // Parsed as a TimeSpan because exact TimeOnly parsing accepts 24:00:00.
        if (targetType == typeof(TimeOnly) &&
            value is BsonString bsonTimeOnlyString &&
            TimeSpan.TryParseExact(bsonTimeOnlyString.Value, TimeOnlyTextFormat, CultureInfo.InvariantCulture, out var timeOfDay))
        {
            return TimeOnly.FromTimeSpan(timeOfDay);
        }

        if (targetType == typeof(TimeSpan) && value is BsonString bsonTimeStampString)
        {
            return TimeSpan.Parse(bsonTimeStampString.Value);
        }

        if (targetType == typeof(Point) && value is BsonDocument pointDoc)
        {
            var longitude = pointDoc.TryGetValue("longitude", out var lon) ? lon.AsDouble : 0d;
            var latitude = pointDoc.TryGetValue("latitude", out var lat) ? lat.AsDouble : 0d;
            return new Point(longitude, latitude);
        }

        if (targetType == typeof(LineString) && value is BsonArray lineStringArray)
        {
            var points = new Point[lineStringArray.Count];
            for (var i = 0; i < lineStringArray.Count; i++)
            {
                var coord = lineStringArray[i] as BsonDocument ?? throw new InvalidOperationException("Expected BsonDocument in LineString array");
                var longitude = coord.TryGetValue("longitude", out var lon) ? lon.AsDouble : 0d;
                var latitude = coord.TryGetValue("latitude", out var lat) ? lat.AsDouble : 0d;
                points[i] = new Point(longitude, latitude);
            }
            return new LineString(points);
        }

        if (targetType == typeof(Polygon) && value is BsonDocument polygonDoc)
        {
            var shellArray = polygonDoc.TryGetValue("shell", out var shellValue)
                ? shellValue as BsonArray ?? new BsonArray()
                : new BsonArray();
            var holesArray = polygonDoc.TryGetValue("holes", out var holesValue)
                ? holesValue as BsonArray ?? new BsonArray()
                : new BsonArray();

            var shell = new LinearRing(DeserializeRing(shellArray));
            var holes = new LinearRing[holesArray.Count];
            for (var i = 0; i < holesArray.Count; i++)
            {
                var holeArray = holesArray[i] as BsonArray ?? new BsonArray();
                holes[i] = new LinearRing(DeserializeRing(holeArray));
            }

            return new Polygon(shell, holes);
        }

        return null;
    }

    /// <summary>
    /// Convert to a <see cref="BsonValue"/> based on the type information in <see cref="JsonSchemaProperty"/>.
    /// </summary>
    /// <param name="value">Value to convert from.</param>
    /// <param name="schemaProperty"><see cref="JsonSchemaProperty"/> with type info.</param>
    /// <returns>Converted value.</returns>
    public static BsonValue ToBsonValueBasedOnSchemaPropertyType(this object? value, JsonSchema schemaProperty) =>
        value.ToBsonValueBasedOnSchemaPropertyType(schemaProperty, TimeOfDayFormat.Date);

    /// <summary>
    /// Convert to a <see cref="BsonValue"/> based on the type information in <see cref="JsonSchemaProperty"/>, storing any <see cref="TimeOnly"/> in the given format.
    /// </summary>
    /// <param name="value">Value to convert from.</param>
    /// <param name="schemaProperty"><see cref="JsonSchemaProperty"/> with type info.</param>
    /// <param name="timeOfDayFormat">The <see cref="TimeOfDayFormat"/> to store times of day in.</param>
    /// <returns>Converted value.</returns>
    public static BsonValue ToBsonValueBasedOnSchemaPropertyType(this object? value, JsonSchema schemaProperty, TimeOfDayFormat timeOfDayFormat)
    {
        if (value is null)
        {
            return BsonNull.Value;
        }

        var type = (schemaProperty.Type == JsonObjectType.None && schemaProperty.HasReference)
                    ? (schemaProperty.Reference?.Type ?? JsonObjectType.None)
                    : schemaProperty.Type;

        if (type.HasFlag(JsonObjectType.Array) && value is IEnumerable enumerable)
        {
            var convertedArray = new BsonArray();
            foreach (var item in enumerable)
            {
                convertedArray.Add(schemaProperty.Item is null ? item.ToBsonValue(timeOfDayFormat) : item.ToBsonValueBasedOnSchemaPropertyType(schemaProperty.Item, timeOfDayFormat));
            }
            return convertedArray;
        }

        if (type.HasFlag(JsonObjectType.Null))
        {
            type ^= JsonObjectType.Null;
        }

        switch (type)
        {
            case JsonObjectType.String:
                return new BsonString(value is string actualString ? actualString : value.ToString()!);

            case JsonObjectType.Boolean:
                return new BsonBoolean(value is bool actualBool ? actualBool : bool.Parse(value.ToString()!));

            case JsonObjectType.Integer:
                return new BsonInt32(value is int actualInt ? actualInt : int.Parse(value.ToString()!));

            case JsonObjectType.Number:
                if (value is decimal decimalValue)
                {
                    return new BsonDecimal128(decimalValue);
                }
                return new BsonDouble(value is double actualDouble ? actualDouble : double.Parse(value.ToString()!));
        }

        // The schema type gives no usable primitive mapping — for example a concept whose reference schema
        // resolves to no primitive type, or any other value the switch does not recognize. Convert by the
        // value's runtime type instead of silently dropping it to null: ToBsonValue unwraps concepts and
        // handles primitives, enums, GUIDs and dates. Losing the value here is how a bare-concept collection
        // (e.g. IReadOnlyList<ConceptAs<string>>) previously persisted empty to MongoDB.
        return value.ToBsonValue(timeOfDayFormat);
    }

    /// <summary>
    /// Convert a CLR value to the correct <see cref="BsonValue"/>, storing any <see cref="TimeOnly"/> it holds in the given format.
    /// </summary>
    /// <param name="input">Input value to convert from.</param>
    /// <param name="timeOfDayFormat">The <see cref="TimeOfDayFormat"/> to store times of day in.</param>
    /// <param name="targetType">Optional target type.</param>
    /// <returns>Converted <see cref="BsonValue"/>.</returns>
    internal static BsonValue ToBsonValue(this object? input, TimeOfDayFormat timeOfDayFormat, Type? targetType = default)
    {
        if (input is null)
        {
            return BsonNull.Value;
        }
        var inputType = input.GetType();

        if (input is byte[] byteArrayValue)
        {
            return new BsonBinaryData(byteArrayValue);
        }

        // The common case - an ExpandoObject, or any string-keyed dictionary - needs no reflection. Going through
        // PropertyInfo for every document of a large collection is what makes converting one expensive.
        if (input is IDictionary<string, object?> stringKeyed)
        {
            var stringKeyedDocument = new BsonDocument();
            foreach (var (key, value) in stringKeyed)
            {
                stringKeyedDocument[key] = ToBsonValue(value, timeOfDayFormat);
            }
            return stringKeyedDocument;
        }

        // Scalars are by far the most common values and none of them is a dictionary, a sequence or a concept.
        // Asking the type those questions is reflection that allocates on every call, per value of a document.
        var isScalar = input is string or bool or int or long or double or DateTime or Guid or decimal;

        if (!isScalar && inputType.IsDictionary())
        {
            var dictionaryType = input.GetType();
            var keyType = dictionaryType.GetKeyType();
            var valueType = dictionaryType.GetValueType();
            var keyValuePairType = typeof(KeyValuePair<,>).MakeGenericType(keyType, valueType);
            var keyProperty = keyValuePairType.GetProperty(nameof(KeyValuePair<object, object>.Key))!;
            var valueProperty = keyValuePairType.GetProperty(nameof(KeyValuePair<object, object>.Value))!;

            var dictionary = input as IEnumerable;
            var dictionaryDocument = new BsonDocument();
            foreach (var keyValuePair in dictionary!)
            {
                var key = keyProperty.GetValue(keyValuePair)?.ToString() ?? string.Empty;
                dictionaryDocument[key] = ToBsonValue(valueProperty.GetValue(keyValuePair), timeOfDayFormat);
            }
            return dictionaryDocument;
        }

        if (!isScalar && inputType.IsEnumerable())
        {
            var array = new BsonArray();
            foreach (var item in (input as IEnumerable)!)
            {
                array.Add(ToBsonValue(item, timeOfDayFormat));
            }
            return array;
        }

        if (!isScalar && input.IsConcept())
        {
            input = input.GetConceptValue();
        }

        if (targetType is not null)
        {
            if ((Nullable.GetUnderlyingType(targetType) ?? targetType) == typeof(decimal))
            {
                input = input switch
                {
                    double value => DecimalValues.FromDouble(value),
                    float value => DecimalValues.FromSingle(value),
                    _ => TypeConversion.Convert(targetType, input)
                };
            }
            else
            {
                input = TypeConversion.Convert(targetType, input);
            }
        }

        if (inputType.IsEnum)
        {
            input = (int)input;
        }

        switch (input)
        {
            case byte actualValue:
                return new BsonInt32(actualValue);

            case sbyte actualValue:
                return new BsonInt32(actualValue);

            case char actualValue:
                return new BsonString(actualValue.ToString());

            case short actualValue:
                return new BsonInt32(actualValue);

            case ushort actualValue:
                return new BsonInt32(actualValue);

            case int actualValue:
                return new BsonInt32(actualValue);

            case uint actualValue:
                return new BsonInt64((int)actualValue);

            case long actualValue:
                return new BsonInt64(actualValue);

            case ulong actualValue:
                return new BsonDecimal128((decimal)actualValue);

            case float actualValue:
                return new BsonDouble(actualValue);

            case double actualValue:
                return new BsonDouble(actualValue);

            case decimal actualValue:
                return new BsonDecimal128(actualValue);

            case bool actualValue:
                return new BsonBoolean(actualValue);

            case string actualValue:
                return new BsonString(actualValue);

            case DateTime actualValue:
                return new BsonDateTime(actualValue);

            case DateTimeOffset actualValue:
                return new BsonDateTime(actualValue.ToUnixTimeMilliseconds());

            case DateOnly actualValue:
                return new BsonDateTime(actualValue.ToDateTime(new TimeOnly(12, 0)));

            case TimeOnly actualValue when timeOfDayFormat == TimeOfDayFormat.Text:
                return new BsonString(FormatTimeOfDay(actualValue));

            case TimeOnly actualValue:
                return new BsonDateTime(BsonUtils.ToMillisecondsSinceEpoch(DateTime.UnixEpoch + actualValue.ToTimeSpan()));

            case TimeSpan actualValue:
                return new BsonString(actualValue.ToString());

            case Guid actualValue:
                return new BsonBinaryData(actualValue, GuidRepresentation.Standard);

            case Type actualValue:
                return new BsonString(actualValue.AssemblyQualifiedName);

            case Uri actualValue:
                return new BsonString(actualValue.ToString());

            case Point pointValue:
                return new BsonDocument
                {
                    ["longitude"] = pointValue.Longitude,
                    ["latitude"] = pointValue.Latitude
                };

            case LineString lineStringValue:
                var array = new BsonArray();
                foreach (var point in lineStringValue.Coordinates)
                {
                    array.Add(new BsonDocument
                    {
                        ["longitude"] = point.Longitude,
                        ["latitude"] = point.Latitude
                    });
                }
                return array;

            case Polygon polygonValue:
                var shellArray = SerializeRing(polygonValue.Shell.Coordinates);
                var holesArray = new BsonArray();
                foreach (var hole in polygonValue.Holes)
                {
                    holesArray.Add(SerializeRing(hole.Coordinates));
                }

                return new BsonDocument
                {
                    ["shell"] = shellArray,
                    ["holes"] = holesArray
                };
        }

        var document = new BsonDocument();
        foreach (var property in inputType.GetProperties())
        {
            var propertyName = property.Name.ToMongoDBPropertyName();
            var propertyValue = property.GetValue(input);
            document.Add(propertyName, propertyValue.ToBsonValue(timeOfDayFormat)!);
        }

        return document;
    }

    /// <summary>
    /// Formats a time of day as the text stored in BSON.
    /// </summary>
    /// <param name="value">The time of day.</param>
    /// <returns>The stored text.</returns>
    internal static string FormatTimeOfDay(TimeOnly value) =>
        value.ToTimeSpan().ToString(TimeOnlyTextFormat, CultureInfo.InvariantCulture);

    static bool TryConvertNullPrimitive(Type targetType, out object? result)
    {
        result = null;

        switch (Type.GetTypeCode(targetType))
        {
            case TypeCode.Int16:
                result = (short)0;
                break;

            case TypeCode.UInt16:
                result = (ushort)0;
                break;

            case TypeCode.Int32:
                result = 0;
                break;

            case TypeCode.UInt32:
                result = 0U;
                break;

            case TypeCode.Int64:
                result = 0L;
                break;

            case TypeCode.UInt64:
                result = 0UL;
                break;

            case TypeCode.Single:
                result = 0F;
                break;

            case TypeCode.Double:
                result = 0D;
                break;

            case TypeCode.Decimal:
                result = 0M;
                break;

            case TypeCode.DateTime:
                result = DateTime.MinValue;
                break;

            case TypeCode.Byte:
                result = (byte)0;
                break;
        }

        return result is not null;
    }

    static BsonArray SerializeRing(Point[] coordinates)
    {
        var ringArray = new BsonArray();
        foreach (var point in coordinates)
        {
            ringArray.Add(new BsonDocument
            {
                ["longitude"] = point.Longitude,
                ["latitude"] = point.Latitude
            });
        }
        return ringArray;
    }

    static Point[] DeserializeRing(BsonArray ringArray)
    {
        var points = new Point[ringArray.Count];
        for (var i = 0; i < ringArray.Count; i++)
        {
            var document = ringArray[i] as BsonDocument ?? throw new InvalidOperationException("Expected BsonDocument in ring");
            var longitude = document.TryGetValue("longitude", out var lon) ? lon.AsDouble : 0d;
            var latitude = document.TryGetValue("latitude", out var lat) ? lat.AsDouble : 0d;
            points[i] = new Point(longitude, latitude);
        }
        return points;
    }

    static bool TryConvertPrimitive(BsonValue value, Type targetType, out object? result)
    {
        result = null;

        switch (Type.GetTypeCode(targetType))
        {
            case TypeCode.Int16:
                result = (short)value.ToInt32();
                break;

            case TypeCode.UInt16:
                result = (ushort)value.ToInt32();
                break;

            case TypeCode.Int32:
                result = value.ToInt32();
                break;

            case TypeCode.UInt32:
                result = (uint)value.ToInt32();
                break;

            case TypeCode.Int64:
                result = value.ToInt64();
                break;

            case TypeCode.UInt64:
                var unsigned = value.ToDecimal();

                // Older writers narrowed UInt64 through Int64 before storing Decimal128.
                result = unsigned < 0 ? unchecked((ulong)value.ToInt64()) : (ulong)unsigned;
                break;

            case TypeCode.Single:
                result = (float)value.ToDouble();
                break;

            case TypeCode.Double:
                result = value.ToDouble();
                break;

            case TypeCode.Decimal:
                result = value is BsonDouble storedDouble ? DecimalValues.FromDouble(storedDouble.Value) : value.ToDecimal();
                break;

            case TypeCode.DateTime:
                result = value.ToUniversalTime();
                break;

            case TypeCode.Byte:
                result = (byte)value.ToInt32();
                break;
        }

        return result is not null;
    }
}
