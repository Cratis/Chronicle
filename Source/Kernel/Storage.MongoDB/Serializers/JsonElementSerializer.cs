// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Buffers;
using System.Globalization;
using System.Text.Json;
using Cratis.Choreography.Storage.MongoDB.Serialization;
using MongoDB.Bson;
using MongoDB.Bson.IO;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;

namespace Cratis.Chronicle.Storage.MongoDB.Serializers;

/// <summary>
/// Represents a BSON serializer for <see cref="JsonElement"/>.
/// </summary>
/// <param name="jsonSerializerOptions">Options for JSON serialization.</param>
[BsonSerializerDisableAutoRegistration]
public class JsonElementSerializer(JsonSerializerOptions jsonSerializerOptions) : SerializerBase<JsonElement>
{
    static readonly JsonWriterSettings _relaxedJson = (JsonWriterSettings)new JsonWriterSettings { OutputMode = JsonOutputMode.RelaxedExtendedJson }.Freeze();

    /// <inheritdoc/>
    public override void Serialize(BsonSerializationContext context, BsonSerializationArgs args, JsonElement value) =>
        BsonValueSerializer.Instance.Serialize(context, ToBsonValue(value));

    /// <inheritdoc/>
    public override JsonElement Deserialize(BsonDeserializationContext context, BsonDeserializationArgs args)
    {
        var bson = BsonValueSerializer.Instance.Deserialize(context);
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            WriteJson(writer, bson);
        }
        return JsonSerializer.Deserialize<JsonElement>(buffer.WrittenSpan, jsonSerializerOptions);
    }

    /// <summary>
    /// Builds documents directly so a JSON member such as "$numberDecimal" is not interpreted as extended JSON.
    /// </summary>
    /// <param name="value">The JSON value to convert.</param>
    /// <returns>The native BSON representation.</returns>
    static BsonValue ToBsonValue(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Object => new BsonDocument(value.EnumerateObject().Select(property => new BsonElement(property.Name, ToBsonValue(property.Value)))),
        JsonValueKind.Array => new BsonArray(value.EnumerateArray().Select(ToBsonValue)),
        JsonValueKind.Number => ToBsonNumber(value),
        _ => ToBsonScalar(value)
    };

    static BsonValue ToBsonScalar(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => new BsonString(value.GetString()),
        JsonValueKind.True or JsonValueKind.False => BsonBoolean.Create(value.GetBoolean()),
        JsonValueKind.Null => BsonNull.Value,
        _ => throw new BsonSerializationException($"Cannot serialize a JSON value of kind {value.ValueKind}.")
    };

    static BsonValue ToBsonNumber(JsonElement value)
    {
        if (value.TryGetInt32(out var int32))
        {
            return new BsonInt32(int32);
        }
        if (value.TryGetInt64(out var int64))
        {
            return new BsonInt64(int64);
        }

        var literal = value.GetRawText();
        if (value.TryGetDouble(out var number) && IsSameNumberLiteral(literal, number))
        {
            return new BsonDouble(number);
        }
        if (Decimal128.TryParse(literal, out var precise))
        {
            return new BsonDecimal128(precise);
        }

        throw new BsonSerializationException("The JSON number cannot be represented without losing precision in BSON.");
    }

    static bool IsSameNumberLiteral(string literal, double number) =>
        double.IsFinite(number) && string.Equals(literal, number.ToString("R", CultureInfo.InvariantCulture), StringComparison.Ordinal);

    static void WriteJson(Utf8JsonWriter writer, BsonValue value)
    {
        switch (value)
        {
            case BsonDocument document:
                WriteDocument(writer, document);
                break;
            case BsonArray array:
                WriteArray(writer, array);
                break;
            case BsonDouble number when double.IsFinite(number.Value):
                writer.WriteNumberValue(number.Value);
                break;
            case BsonDecimal128 number when !Decimal128.IsNaN(number.Value) && !Decimal128.IsInfinity(number.Value):
                writer.WriteRawValue(number.Value.ToString());
                break;
            default:
                writer.WriteRawValue(value.ToJson(_relaxedJson));
                break;
        }
    }

    static void WriteDocument(Utf8JsonWriter writer, BsonDocument document)
    {
        writer.WriteStartObject();
        foreach (var element in document)
        {
            writer.WritePropertyName(element.Name);
            WriteJson(writer, element.Value);
        }
        writer.WriteEndObject();
    }

    static void WriteArray(Utf8JsonWriter writer, BsonArray array)
    {
        writer.WriteStartArray();
        foreach (var item in array)
        {
            WriteJson(writer, item);
        }
        writer.WriteEndArray();
    }
}
