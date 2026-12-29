// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;

namespace Cratis.Chronicle.Integration.for_ExternalServiceSinks;

/// <summary>
/// Writes and reads the protobuf wire format of the few messages the in-process gRPC service speaks, and writes the
/// descriptor set that describes them, so the spec service depends on nothing the kernel uses.
/// </summary>
public static class ProtobufWire
{
    const int Optional = 1;
    const int Int32 = 5;
    const int Bool = 8;
    const int String = 9;

    /// <summary>
    /// Gets the serialized 'FileDescriptorSet' of 'customers.Customers' with unary 'Put(Customer) returns Ack', 'Get(GetRequest) returns Customer' and 'Delete(GetRequest) returns Ack'.
    /// </summary>
    /// <returns>The serialized set.</returns>
    public static byte[] DescriptorSet()
    {
        var customer = MessageOf("Customer", FieldOf("id", 1, String), FieldOf("name", 2, String), FieldOf("age", 3, Int32), FieldOf("active", 4, Bool));
        var getRequest = MessageOf("GetRequest", FieldOf("id", 1, String));
        var ack = MessageOf("Ack");
        var service = Concat(
            Text(1, "Customers"),
            Embedded(2, MethodOf("Put", ".customers.Customer", ".customers.Ack")),
            Embedded(2, MethodOf("Get", ".customers.GetRequest", ".customers.Customer")),
            Embedded(2, MethodOf("Delete", ".customers.GetRequest", ".customers.Ack")));
        var file = Concat(
            Text(1, "customers.proto"),
            Text(2, "customers"),
            Embedded(4, customer),
            Embedded(4, getRequest),
            Embedded(4, ack),
            Embedded(6, service),
            Text(12, "proto3"));
        return Embedded(1, file);
    }

    /// <summary>
    /// Serializes a 'Customer' message.
    /// </summary>
    /// <param name="id">The id.</param>
    /// <param name="name">The name.</param>
    /// <param name="age">The age.</param>
    /// <param name="active">Whether the customer is active.</param>
    /// <returns>The serialized message.</returns>
    public static byte[] Customer(string id, string name, int age, bool active) =>
        Concat(Text(1, id), Text(2, name), Varint(3, age), Varint(4, active ? 1 : 0));

    /// <summary>
    /// Wraps a message in a gRPC frame.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <returns>The frame.</returns>
    public static byte[] Frame(byte[] message)
    {
        var frame = new byte[5 + message.Length];
        frame[1] = (byte)(message.Length >> 24);
        frame[2] = (byte)(message.Length >> 16);
        frame[3] = (byte)(message.Length >> 8);
        frame[4] = (byte)message.Length;
        message.CopyTo(frame, 5);
        return frame;
    }

    /// <summary>
    /// Reads the fields of a message into numbers and text; varints become their number as text.
    /// </summary>
    /// <param name="message">The serialized message.</param>
    /// <returns>The field values by field number.</returns>
    public static Dictionary<int, string> Read(byte[] message)
    {
        var fields = new Dictionary<int, string>();
        var position = 0;
        while (position < message.Length)
        {
            var tag = (int)ReadVarint(message, ref position);
            var number = tag >> 3;
            if ((tag & 7) == 0)
            {
                fields[number] = ReadVarint(message, ref position).ToString();
            }
            else
            {
                var length = (int)ReadVarint(message, ref position);
                fields[number] = Encoding.UTF8.GetString(message, position, length);
                position += length;
            }
        }

        return fields;
    }

    static byte[] MessageOf(string name, params byte[][] fields) => Concat(Text(1, name), Concat(fields.Select(_ => Embedded(2, _)).ToArray()));

    static byte[] MethodOf(string name, string input, string output) => Concat(Text(1, name), Text(2, input), Text(3, output));

    static byte[] FieldOf(string name, int number, int type) => Concat(Text(1, name), Varint(3, number), Varint(4, Optional), Varint(5, type));

    static byte[] Concat(params byte[][] parts) => [.. parts.SelectMany(_ => _)];

    static byte[] Text(int field, string value) => Embedded(field, Encoding.UTF8.GetBytes(value));

    static byte[] Embedded(int field, byte[] value) => Concat(WriteVarint((ulong)((field << 3) | 2)), WriteVarint((ulong)value.Length), value);

    static byte[] Varint(int field, int value) => Concat(WriteVarint((ulong)(field << 3)), WriteVarint((ulong)value));

    static byte[] WriteVarint(ulong value)
    {
        var bytes = new List<byte>();
        while (value >= 0x80)
        {
            bytes.Add((byte)(value | 0x80));
            value >>= 7;
        }

        bytes.Add((byte)value);
        return [.. bytes];
    }

    static ulong ReadVarint(byte[] message, ref int position)
    {
        ulong result = 0;
        var shift = 0;
        while (true)
        {
            var b = message[position++];
            result |= (ulong)(b & 0x7f) << shift;
            if ((b & 0x80) == 0) return result;
            shift += 7;
        }
    }
}
