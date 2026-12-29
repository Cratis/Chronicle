// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Json;
using Google.Protobuf;
using Google.Protobuf.Reflection;

namespace Cratis.Chronicle.ExternalServices;

/// <summary>
/// Encodes a JSON object as the wire form of a protobuf message, described by a <see cref="MessageDescriptor"/>. It is the inverse of
/// the capture engine's <c language="csharp">ProtobufMessageDecoder</c>: no generated message type is needed, because the service is only known from its
/// reflection or the descriptor set the client supplied.
/// </summary>
public static class ProtobufMessageEncoder
{
    /// <summary>
    /// Encode a JSON object as a protobuf message.
    /// </summary>
    /// <param name="descriptor">The <see cref="MessageDescriptor"/> of the message.</param>
    /// <param name="value">The JSON object to encode. Properties the message has no field for are not encoded; names match a field by its JSON name or its proto name, ignoring case and underscores.</param>
    /// <returns>The encoded message.</returns>
    public static byte[] Encode(MessageDescriptor descriptor, JsonObject value)
    {
        using var stream = new MemoryStream();
        using var output = new CodedOutputStream(stream, true);
        WriteMessage(output, descriptor, value);
        output.Flush();
        return stream.ToArray();
    }

    static void WriteMessage(CodedOutputStream output, MessageDescriptor descriptor, JsonNode? node)
    {
        switch (descriptor.FullName)
        {
            case "google.protobuf.Timestamp":
                WriteTimestamp(output, node);
                return;
            case "google.protobuf.Struct":
            case "google.protobuf.Value":
            case "google.protobuf.ListValue":
                WriteWellKnownJson(output, descriptor, node);
                return;
            case "google.protobuf.BoolValue":
            case "google.protobuf.StringValue":
            case "google.protobuf.BytesValue":
            case "google.protobuf.Int32Value":
            case "google.protobuf.Int64Value":
            case "google.protobuf.UInt32Value":
            case "google.protobuf.UInt64Value":
            case "google.protobuf.FloatValue":
            case "google.protobuf.DoubleValue":
                WriteScalar(output, descriptor.Fields[1], node);
                return;
        }

        if (node is not JsonObject obj) return;

        foreach (var field in descriptor.Fields.InDeclarationOrder())
        {
            var property = FindProperty(obj, field);
            if (property is null) continue;

            WriteField(output, field, property);
        }
    }

    static JsonNode? FindProperty(JsonObject obj, FieldDescriptor field)
    {
        foreach (var (name, node) in obj)
        {
            if (node is null) continue;
            if (Matches(name, field.Name) || Matches(name, field.JsonName)) return node;
        }

        return null;
    }

    static bool Matches(string name, string fieldName) =>
        string.Equals(name.Replace("_", string.Empty), fieldName.Replace("_", string.Empty), StringComparison.OrdinalIgnoreCase);

    static void WriteField(CodedOutputStream output, FieldDescriptor field, JsonNode node)
    {
        if (field.IsMap)
        {
            if (node is not JsonObject map) return;
            var entry = field.MessageType.Fields.InDeclarationOrder();
            foreach (var (key, item) in map)
            {
                if (item is null) continue;
                output.WriteTag(field.FieldNumber, WireFormat.WireType.LengthDelimited);
                output.WriteBytes(ByteString.CopyFrom(EncodeMapEntry(entry, key, item)));
            }

            return;
        }

        if (field.IsRepeated)
        {
            if (node is not JsonArray array) return;
            foreach (var item in array)
            {
                if (item is not null) WriteSingle(output, field, item);
            }

            return;
        }

        WriteSingle(output, field, node);
    }

    static byte[] EncodeMapEntry(IList<FieldDescriptor> entry, string key, JsonNode value)
    {
        using var buffer = new MemoryStream();
        using var output = new CodedOutputStream(buffer, true);
        WriteField(output, entry[0], JsonValue.Create(key));
        WriteField(output, entry[1], value);
        output.Flush();
        return buffer.ToArray();
    }

    static void WriteSingle(CodedOutputStream output, FieldDescriptor field, JsonNode node)
    {
        if (field.FieldType is FieldType.Message or FieldType.Group)
        {
            using var buffer = new MemoryStream();
            using var inner = new CodedOutputStream(buffer, true);
            WriteMessage(inner, field.MessageType, node);
            inner.Flush();
            output.WriteTag(field.FieldNumber, WireFormat.WireType.LengthDelimited);
            output.WriteBytes(ByteString.CopyFrom(buffer.ToArray()));
            return;
        }

        output.WriteTag(field.FieldNumber, WireTypeOf(field.FieldType));
        WriteScalar(output, field, node, tagWritten: true);
    }

    static WireFormat.WireType WireTypeOf(FieldType type) => type switch
    {
        FieldType.Double or FieldType.Fixed64 or FieldType.SFixed64 => WireFormat.WireType.Fixed64,
        FieldType.Float or FieldType.Fixed32 or FieldType.SFixed32 => WireFormat.WireType.Fixed32,
        FieldType.String or FieldType.Bytes or FieldType.Message => WireFormat.WireType.LengthDelimited,
        _ => WireFormat.WireType.Varint
    };

    static void WriteScalar(CodedOutputStream output, FieldDescriptor field, JsonNode? node, bool tagWritten = false)
    {
        if (!tagWritten)
        {
            // A wrapper message: the value is field 1.
            output.WriteTag(field.FieldNumber, WireTypeOf(field.FieldType));
        }

        switch (field.FieldType)
        {
            case FieldType.Double: output.WriteDouble(Convert.ToDouble(Text(node), CultureInfo.InvariantCulture)); break;
            case FieldType.Float: output.WriteFloat(Convert.ToSingle(Text(node), CultureInfo.InvariantCulture)); break;
            case FieldType.Int64: output.WriteInt64(ToInt64(node)); break;
            case FieldType.UInt64: output.WriteUInt64((ulong)ToInt64(node)); break;
            case FieldType.Int32: output.WriteInt32((int)ToInt64(node)); break;
            case FieldType.Fixed64: output.WriteFixed64((ulong)ToInt64(node)); break;
            case FieldType.Fixed32: output.WriteFixed32((uint)ToInt64(node)); break;
            case FieldType.Bool: output.WriteBool(ToBool(node)); break;
            case FieldType.String: output.WriteString(Text(node)); break;
            case FieldType.Bytes: output.WriteBytes(ByteString.FromBase64(Text(node))); break;
            case FieldType.UInt32: output.WriteUInt32((uint)ToInt64(node)); break;
            case FieldType.SFixed32: output.WriteSFixed32((int)ToInt64(node)); break;
            case FieldType.SFixed64: output.WriteSFixed64(ToInt64(node)); break;
            case FieldType.SInt32: output.WriteSInt32((int)ToInt64(node)); break;
            case FieldType.SInt64: output.WriteSInt64(ToInt64(node)); break;
            case FieldType.Enum: output.WriteEnum(ToEnum(field, node)); break;
            default: throw new InvalidOperationException($"Field '{field.Name}' of type {field.FieldType} cannot be encoded.");
        }
    }

    static int ToEnum(FieldDescriptor field, JsonNode? node)
    {
        var text = Text(node);
        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)) return number;
        var value = field.EnumType.Values.FirstOrDefault(_ => string.Equals(_.Name, text, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"'{text}' is not a value of enum {field.EnumType.FullName}.");
        return value.Number;
    }

    static long ToInt64(JsonNode? node)
    {
        var text = Text(node);
        if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)) return number;
        return (long)Convert.ToDecimal(text, CultureInfo.InvariantCulture);
    }

    static bool ToBool(JsonNode? node) => node is JsonValue value && value.TryGetValue<bool>(out var boolean)
        ? boolean
        : bool.Parse(Text(node));

    static string Text(JsonNode? node) => node switch
    {
        null => string.Empty,
        JsonValue value when value.GetValueKind() == JsonValueKind.String => JsonValues.GetString(value),
        _ => node.ToJsonString().Trim('"')
    };

    static void WriteTimestamp(CodedOutputStream output, JsonNode? node)
    {
        var text = Text(node);

        // A time without a date goes on the first day. Parsing it alone would add today's date, so a replay would send another value.
        var moment = TimeOnly.TryParseExact(text, "HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture, DateTimeStyles.None, out var clock)
            ? new DateTimeOffset(DateOnly.MinValue.ToDateTime(clock), TimeSpan.Zero)
            : DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal).ToUniversalTime();
        var seconds = moment.ToUnixTimeSeconds();
        var subSecondTicks = moment.Ticks % TimeSpan.TicksPerSecond;
        var nanos = (int)(subSecondTicks * 100);
        output.WriteTag(1, WireFormat.WireType.Varint);
        output.WriteInt64(seconds);
        output.WriteTag(2, WireFormat.WireType.Varint);
        output.WriteInt32(nanos);
    }

    static void WriteWellKnownJson(CodedOutputStream output, MessageDescriptor descriptor, JsonNode? node)
    {
        switch (descriptor.FullName)
        {
            case "google.protobuf.Struct":
                if (node is JsonObject obj)
                {
                    foreach (var (key, item) in obj)
                    {
                        using var buffer = new MemoryStream();
                        using var entry = new CodedOutputStream(buffer, true);
                        entry.WriteTag(1, WireFormat.WireType.LengthDelimited);
                        entry.WriteString(key);
                        entry.WriteTag(2, WireFormat.WireType.LengthDelimited);
                        entry.WriteBytes(ByteString.CopyFrom(EncodeValue(item)));
                        entry.Flush();
                        output.WriteTag(1, WireFormat.WireType.LengthDelimited);
                        output.WriteBytes(ByteString.CopyFrom(buffer.ToArray()));
                    }
                }

                break;
            case "google.protobuf.ListValue":
                if (node is JsonArray array)
                {
                    foreach (var item in array)
                    {
                        output.WriteTag(1, WireFormat.WireType.LengthDelimited);
                        output.WriteBytes(ByteString.CopyFrom(EncodeValue(item)));
                    }
                }

                break;
            default:
                foreach (var raw in EncodeValue(node)) output.WriteRawTag(raw);
                break;
        }
    }

    static byte[] EncodeValue(JsonNode? node)
    {
        using var stream = new MemoryStream();
        using var output = new CodedOutputStream(stream, true);
        switch (node)
        {
            case null:
                output.WriteTag(1, WireFormat.WireType.Varint);
                output.WriteEnum(0);
                break;
            case JsonObject obj:
                output.WriteTag(5, WireFormat.WireType.LengthDelimited);
                output.WriteBytes(ByteString.CopyFrom(StructBytes(obj)));
                break;
            case JsonArray array:
                output.WriteTag(6, WireFormat.WireType.LengthDelimited);
                output.WriteBytes(ByteString.CopyFrom(ListBytes(array)));
                break;
            case JsonValue value:
                switch (value.GetValueKind())
                {
                    case JsonValueKind.String:
                        output.WriteTag(3, WireFormat.WireType.LengthDelimited);
                        output.WriteString(JsonValues.GetString(value));
                        break;
                    case JsonValueKind.Number:
                        output.WriteTag(2, WireFormat.WireType.Fixed64);
                        output.WriteDouble(Convert.ToDouble(value.ToJsonString(), CultureInfo.InvariantCulture));
                        break;
                    case JsonValueKind.True:
                    case JsonValueKind.False:
                        output.WriteTag(4, WireFormat.WireType.Varint);
                        output.WriteBool(value.GetValue<bool>());
                        break;
                    default:
                        output.WriteTag(1, WireFormat.WireType.Varint);
                        output.WriteEnum(0);
                        break;
                }

                break;
        }

        output.Flush();
        return stream.ToArray();
    }

    static byte[] StructBytes(JsonObject obj)
    {
        using var stream = new MemoryStream();
        using var output = new CodedOutputStream(stream, true);
        foreach (var (key, item) in obj)
        {
            using var buffer = new MemoryStream();
            using var entry = new CodedOutputStream(buffer, true);
            entry.WriteTag(1, WireFormat.WireType.LengthDelimited);
            entry.WriteString(key);
            entry.WriteTag(2, WireFormat.WireType.LengthDelimited);
            entry.WriteBytes(ByteString.CopyFrom(EncodeValue(item)));
            entry.Flush();
            output.WriteTag(1, WireFormat.WireType.LengthDelimited);
            output.WriteBytes(ByteString.CopyFrom(buffer.ToArray()));
        }

        output.Flush();
        return stream.ToArray();
    }

    static byte[] ListBytes(JsonArray array)
    {
        using var stream = new MemoryStream();
        using var output = new CodedOutputStream(stream, true);
        foreach (var item in array)
        {
            output.WriteTag(1, WireFormat.WireType.LengthDelimited);
            output.WriteBytes(ByteString.CopyFrom(EncodeValue(item)));
        }

        output.Flush();
        return stream.ToArray();
    }
}
