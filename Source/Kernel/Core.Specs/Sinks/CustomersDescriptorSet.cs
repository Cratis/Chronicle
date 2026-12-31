// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias GoogleProtobuf;

using GoogleProtobuf::Google.Protobuf;

namespace Cratis.Chronicle.Sinks;

/// <summary>
/// Builds the serialized 'FileDescriptorSet' of a 'customers.Customers' service for specs, by writing its wire format.
/// </summary>
public static class CustomersDescriptorSet
{
    const int Optional = 1;
    const int Repeated = 3;
    const int Double = 1;
    const int Int64 = 3;
    const int Int32 = 5;
    const int Bool = 8;
    const int String = 9;
    const int Message = 11;

    /// <summary>
    /// Gets the set: 'Customer', 'Address', 'GetRequest', 'PutRequest' and 'Ack' messages, and a service with unary
    /// 'Put(Customer)', 'PutWrapped(PutRequest)', 'Get(GetRequest) returns Customer', 'GetWrapped(GetRequest) returns GetResponse' and 'Delete(GetRequest)' methods.
    /// </summary>
    /// <returns>The serialized set.</returns>
    public static byte[] Create()
    {
        var address = MessageOf("Address", Field("street", 1, Optional, String), Field("city", 2, Optional, String));
        var customer = MessageOf(
            "Customer",
            Field("id", 1, Optional, String),
            Field("name", 2, Optional, String),
            Field("age", 3, Optional, Int32),
            Field("active", 4, Optional, Bool),
            Field("tags", 6, Repeated, String),
            Field("address", 7, Optional, Message, ".customers.Address"),
            Field("balance", 8, Optional, Int64),
            Field("score", 9, Optional, Double),
            Field("opens_at", 10, Optional, Message, ".google.protobuf.Timestamp"));
        var getRequest = MessageOf("GetRequest", Field("id", 1, Optional, String));
        var putRequest = MessageOf("PutRequest", Field("id", 1, Optional, String), Field("customer", 2, Optional, Message, ".customers.Customer"));
        var getResponse = MessageOf("GetResponse", Field("customer", 1, Optional, Message, ".customers.Customer"));
        var ack = MessageOf("Ack");
        var service = Bytes(_ =>
        {
            Text(_, 1, "Customers");
            Embedded(_, 2, MethodOf("Put", ".customers.Customer", ".customers.Ack"));
            Embedded(_, 2, MethodOf("PutWrapped", ".customers.PutRequest", ".customers.Ack"));
            Embedded(_, 2, MethodOf("Get", ".customers.GetRequest", ".customers.Customer"));
            Embedded(_, 2, MethodOf("GetWrapped", ".customers.GetRequest", ".customers.GetResponse"));
            Embedded(_, 2, MethodOf("Delete", ".customers.GetRequest", ".customers.Ack"));
        });
        var file = Bytes(_ =>
        {
            Text(_, 1, "customers.proto");
            Text(_, 2, "customers");
            Text(_, 3, "google/protobuf/timestamp.proto");
            Embedded(_, 4, address);
            Embedded(_, 4, customer);
            Embedded(_, 4, getRequest);
            Embedded(_, 4, putRequest);
            Embedded(_, 4, getResponse);
            Embedded(_, 4, ack);
            Embedded(_, 6, service);
            Text(_, 12, "proto3");
        });

        return Bytes(_ => Embedded(_, 1, file));
    }

    /// <summary>
    /// Serializes a 'Customer' message.
    /// </summary>
    /// <param name="id">The id.</param>
    /// <param name="name">The name.</param>
    /// <param name="age">The age.</param>
    /// <returns>The serialized message.</returns>
    public static byte[] Customer(string id, string name, int age) => Bytes(_ =>
    {
        Text(_, 1, id);
        Text(_, 2, name);
        _.WriteTag(3, WireFormat.WireType.Varint);
        _.WriteInt32(age);
    });

    static byte[] MessageOf(string name, params byte[][] fields) => Bytes(_ =>
    {
        Text(_, 1, name);
        foreach (var field in fields) Embedded(_, 2, field);
    });

    static byte[] MethodOf(string name, string input, string output) => Bytes(_ =>
    {
        Text(_, 1, name);
        Text(_, 2, input);
        Text(_, 3, output);
    });

    static byte[] Field(string name, int number, int label, int type, string? typeName = null) =>
        Bytes(_ =>
        {
            Text(_, 1, name);
            Number(_, 3, number);
            Number(_, 4, label);
            Number(_, 5, type);
            if (typeName is not null) Text(_, 6, typeName);
        });

    static byte[] Bytes(Action<CodedOutputStream> write)
    {
        using var stream = new MemoryStream();
        var output = new CodedOutputStream(stream);
        write(output);
        output.Flush();
        return stream.ToArray();
    }

    static void Text(CodedOutputStream output, int field, string value)
    {
        output.WriteTag(field, WireFormat.WireType.LengthDelimited);
        output.WriteString(value);
    }

    static void Number(CodedOutputStream output, int field, int value)
    {
        output.WriteTag(field, WireFormat.WireType.Varint);
        output.WriteInt32(value);
    }

    static void Embedded(CodedOutputStream output, int field, byte[] value)
    {
        output.WriteTag(field, WireFormat.WireType.LengthDelimited);
        output.WriteBytes(ByteString.CopyFrom(value));
    }
}
