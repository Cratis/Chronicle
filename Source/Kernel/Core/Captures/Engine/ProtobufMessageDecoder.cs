// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Google.Protobuf;
using Google.Protobuf.Reflection;

namespace Cratis.Chronicle.Captures.Engine;

/// <summary>
/// Decodes protobuf messages into JSON from their descriptors alone, for reading what a gRPC external service answers
/// without having its generated types.
/// </summary>
/// <remarks>
/// Properties carry the names the fields have in the <c>.proto</c> file (<c>maker_name</c>), the names a capture's
/// <c>$.path</c> uses. 64-bit integers are JSON numbers, bytes are base64, enums are their names, maps are objects and
/// repeated fields are arrays. <c>google.protobuf.Struct</c>, <c>Value</c>, <c>ListValue</c>, <c>Timestamp</c>,
/// <c>Duration</c> and the wrapper types are the JSON they stand for.
/// </remarks>
public static class ProtobufMessageDecoder
{
    /// <summary>
    /// Decode a serialized message into a JSON object.
    /// </summary>
    /// <param name="descriptor">The <see cref="MessageDescriptor"/> of the message.</param>
    /// <param name="data">The serialized message.</param>
    /// <returns>The message as a <see cref="JsonObject"/>.</returns>
    public static JsonObject Decode(MessageDescriptor descriptor, ReadOnlyMemory<byte> data) =>
        DecodeMessage(descriptor, data) as JsonObject ?? [];

    static JsonNode? DecodeMessage(MessageDescriptor descriptor, ReadOnlyMemory<byte> data)
    {
        switch (descriptor.FullName)
        {
            case "google.protobuf.Struct":
                return DecodeStruct(descriptor, data);
            case "google.protobuf.Value":
                return DecodeValue(descriptor, data);
            case "google.protobuf.ListValue":
                return DecodeListValue(descriptor, data);
            case "google.protobuf.Timestamp":
                return DecodeTimestamp(data);
            case "google.protobuf.Duration":
                return DecodeDuration(data);
            case "google.protobuf.BoolValue":
            case "google.protobuf.StringValue":
            case "google.protobuf.BytesValue":
            case "google.protobuf.Int32Value":
            case "google.protobuf.Int64Value":
            case "google.protobuf.UInt32Value":
            case "google.protobuf.UInt64Value":
            case "google.protobuf.FloatValue":
            case "google.protobuf.DoubleValue":
                return DecodeWrapper(descriptor, data);
        }

        var result = new JsonObject();
        var input = new CodedInputStream(data.ToArray());
        uint tag;
        while ((tag = input.ReadTag()) != 0)
        {
            var field = descriptor.FindFieldByNumber(WireFormat.GetTagFieldNumber(tag));
            if (field is null)
            {
                SkipField(input, tag);
                continue;
            }

            ReadField(result, field, tag, input);
        }

        return result;
    }

    static void ReadField(JsonObject result, FieldDescriptor field, uint tag, CodedInputStream input)
    {
        if (field.IsMap)
        {
            var map = result[field.Name] as JsonObject ?? [];
            result[field.Name] = map;
            var entry = field.MessageType.Fields.InDeclarationOrder();
            var entryData = input.ReadBytes().ToByteArray();
            var (key, value) = DecodeMapEntry(entry[0], entry[1], entryData);
            map[key] = value;
            return;
        }

        if (field.IsRepeated)
        {
            var array = result[field.Name] as JsonArray ?? [];
            result[field.Name] = array;
            if (WireFormat.GetTagWireType(tag) == WireFormat.WireType.LengthDelimited && IsPackable(field.FieldType))
            {
                var packed = new CodedInputStream(input.ReadBytes().ToByteArray());
                while (!packed.IsAtEnd)
                {
                    array.Add(ReadScalar(field, packed));
                }

                return;
            }

            array.Add(ReadValue(field, input));
            return;
        }

        result[field.Name] = ReadValue(field, input);
    }

    static (string Key, JsonNode? Value) DecodeMapEntry(FieldDescriptor keyField, FieldDescriptor valueField, byte[] data)
    {
        var input = new CodedInputStream(data);
        JsonNode? key = null;
        JsonNode? value = null;
        uint tag;
        while ((tag = input.ReadTag()) != 0)
        {
            switch (WireFormat.GetTagFieldNumber(tag))
            {
                case 1:
                    key = ReadValue(keyField, input);
                    break;
                case 2:
                    value = ReadValue(valueField, input);
                    break;
                default:
                    SkipField(input, tag);
                    break;
            }
        }

        return (key?.ToString() ?? string.Empty, value);
    }

    static JsonNode? ReadValue(FieldDescriptor field, CodedInputStream input) =>
        field.FieldType == FieldType.Message || field.FieldType == FieldType.Group
            ? DecodeMessage(field.MessageType, input.ReadBytes().ToByteArray())
            : ReadScalar(field, input);

    static JsonNode? ReadScalar(FieldDescriptor field, CodedInputStream input) => field.FieldType switch
    {
        FieldType.Double => JsonValue.Create(input.ReadDouble()),
        FieldType.Float => JsonValue.Create(input.ReadFloat()),
        FieldType.Int64 => JsonValue.Create(input.ReadInt64()),
        FieldType.UInt64 => JsonValue.Create(input.ReadUInt64()),
        FieldType.Int32 => JsonValue.Create(input.ReadInt32()),
        FieldType.Fixed64 => JsonValue.Create(input.ReadFixed64()),
        FieldType.Fixed32 => JsonValue.Create(input.ReadFixed32()),
        FieldType.Bool => JsonValue.Create(input.ReadBool()),
        FieldType.String => JsonValue.Create(input.ReadString()),
        FieldType.Bytes => JsonValue.Create(Convert.ToBase64String(input.ReadBytes().ToByteArray())),
        FieldType.UInt32 => JsonValue.Create(input.ReadUInt32()),
        FieldType.SFixed32 => JsonValue.Create(input.ReadSFixed32()),
        FieldType.SFixed64 => JsonValue.Create(input.ReadSFixed64()),
        FieldType.SInt32 => JsonValue.Create(input.ReadSInt32()),
        FieldType.SInt64 => JsonValue.Create(input.ReadSInt64()),
        FieldType.Enum => EnumValue(field, input.ReadEnum()),
        _ => null
    };

    static JsonNode? EnumValue(FieldDescriptor field, int number) =>
        field.EnumType.FindValueByNumber(number) is { } value ? JsonValue.Create(value.Name) : JsonValue.Create(number);

    static bool IsPackable(FieldType type) => type is not (FieldType.String or FieldType.Bytes or FieldType.Message or FieldType.Group);

    static void SkipField(CodedInputStream input, uint tag) => input.SkipLastField();

    static JsonNode? DecodeStruct(MessageDescriptor descriptor, ReadOnlyMemory<byte> data)
    {
        var result = new JsonObject();
        var fields = descriptor.FindFieldByNumber(1);
        var input = new CodedInputStream(data.ToArray());
        uint tag;
        while ((tag = input.ReadTag()) != 0)
        {
            if (WireFormat.GetTagFieldNumber(tag) != 1)
            {
                SkipField(input, tag);
                continue;
            }

            var entry = fields.MessageType.Fields.InDeclarationOrder();
            var (key, value) = DecodeMapEntry(entry[0], entry[1], input.ReadBytes().ToByteArray());
            result[key] = value;
        }

        return result;
    }

    static JsonNode? DecodeValue(MessageDescriptor descriptor, ReadOnlyMemory<byte> data)
    {
        JsonNode? result = null;
        var input = new CodedInputStream(data.ToArray());
        uint tag;
        while ((tag = input.ReadTag()) != 0)
        {
            var field = descriptor.FindFieldByNumber(WireFormat.GetTagFieldNumber(tag));
            if (field is null)
            {
                SkipField(input, tag);
                continue;
            }

            result = field.FieldType switch
            {
                FieldType.Enum => ReadNull(input),
                FieldType.Message => DecodeMessage(field.MessageType, input.ReadBytes().ToByteArray()),
                _ => ReadScalar(field, input)
            };
        }

        return result;
    }

    static JsonNode? ReadNull(CodedInputStream input)
    {
        input.ReadEnum();
        return null;
    }

    static JsonNode? DecodeListValue(MessageDescriptor descriptor, ReadOnlyMemory<byte> data)
    {
        var result = new JsonArray();
        var valueDescriptor = descriptor.FindFieldByNumber(1).MessageType;
        var input = new CodedInputStream(data.ToArray());
        uint tag;
        while ((tag = input.ReadTag()) != 0)
        {
            if (WireFormat.GetTagFieldNumber(tag) == 1)
            {
                result.Add(DecodeValue(valueDescriptor, input.ReadBytes().ToByteArray()));
            }
            else
            {
                SkipField(input, tag);
            }
        }

        return result;
    }

    static JsonNode? DecodeTimestamp(ReadOnlyMemory<byte> data)
    {
        var (seconds, nanos) = ReadSecondsAndNanos(data);
        var instant = DateTimeOffset.UnixEpoch.AddSeconds(seconds).AddTicks(nanos / 100);
        return JsonValue.Create(instant.UtcDateTime.ToString("O"));
    }

    static JsonNode? DecodeDuration(ReadOnlyMemory<byte> data)
    {
        var (seconds, nanos) = ReadSecondsAndNanos(data);
        var value = seconds + (nanos / 1_000_000_000m);
        return JsonValue.Create($"{value.ToString(System.Globalization.CultureInfo.InvariantCulture)}s");
    }

    static (long Seconds, int Nanos) ReadSecondsAndNanos(ReadOnlyMemory<byte> data)
    {
        long seconds = 0;
        var nanos = 0;
        var input = new CodedInputStream(data.ToArray());
        uint tag;
        while ((tag = input.ReadTag()) != 0)
        {
            switch (WireFormat.GetTagFieldNumber(tag))
            {
                case 1:
                    seconds = input.ReadInt64();
                    break;
                case 2:
                    nanos = input.ReadInt32();
                    break;
                default:
                    SkipField(input, tag);
                    break;
            }
        }

        return (seconds, nanos);
    }

    static JsonNode? DecodeWrapper(MessageDescriptor descriptor, ReadOnlyMemory<byte> data)
    {
        var field = descriptor.FindFieldByNumber(1);
        var input = new CodedInputStream(data.ToArray());
        JsonNode? result = null;
        uint tag;
        while ((tag = input.ReadTag()) != 0)
        {
            if (WireFormat.GetTagFieldNumber(tag) == 1)
            {
                result = ReadScalar(field, input);
            }
            else
            {
                SkipField(input, tag);
            }
        }

        return result;
    }
}
