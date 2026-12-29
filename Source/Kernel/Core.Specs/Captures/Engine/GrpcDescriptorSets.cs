// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias GoogleProtobuf;

using GoogleProtobuf::Google.Protobuf;
using GoogleProtobuf::Google.Protobuf.WellKnownTypes;

namespace Cratis.Chronicle.Captures.Engine;

/// <summary>
/// Builds serialized 'FileDescriptorSet's for specs, by writing their wire format: the message types of descriptor.proto are
/// declared by both Google.Protobuf and protobuf-net.Reflection, so a spec cannot name them.
/// </summary>
public static class GrpcDescriptorSets
{
    const int Optional = 1;
    const int Repeated = 3;
    const int String = 9;
    const int Message = 11;

    /// <summary>
    /// A 'spectrum.Resolver' service whose 'FindVessels' takes 'google.protobuf.Empty' and answers a repeated 'Vessel'.
    /// </summary>
    /// <param name="includeWellKnownTypes">Whether the set carries 'google/protobuf/empty.proto' it imports.</param>
    /// <param name="nameField">What the second field of 'Vessel' is called.</param>
    /// <returns>The serialized set.</returns>
    public static byte[] Vessels(bool includeWellKnownTypes, string nameField = "name")
    {
        var vessel = Bytes(_ =>
        {
            Text(_, 1, "Vessel");
            Embedded(_, 2, Field("imo", 1, Optional, String));
            Embedded(_, 2, Field(nameField, 2, Optional, String));
        });
        var response = Bytes(_ =>
        {
            Text(_, 1, "VesselsResponse");
            Embedded(_, 2, Field("vessels", 1, Repeated, Message, ".spectrum.Vessel"));
        });
        var service = Bytes(_ =>
        {
            Text(_, 1, "Resolver");
            Embedded(_, 2, Bytes(method =>
            {
                Text(method, 1, "FindVessels");
                Text(method, 2, ".google.protobuf.Empty");
                Text(method, 3, ".spectrum.VesselsResponse");
            }));
        });
        var file = Bytes(_ =>
        {
            Text(_, 1, "spectrum.proto");
            Text(_, 2, "spectrum");
            Text(_, 3, "google/protobuf/empty.proto");
            Embedded(_, 4, vessel);
            Embedded(_, 4, response);
            Embedded(_, 6, service);
            Text(_, 12, "proto3");
        });

        return Bytes(_ =>
        {
            if (includeWellKnownTypes)
            {
                Embedded(_, 1, EmptyReflection.Descriptor.SerializedData.ToByteArray());
            }

            Embedded(_, 1, file);
        });
    }

    /// <summary>
    /// What 'FindVessels' answers with: a 'VesselsResponse' of one vessel, serialized.
    /// </summary>
    /// <param name="imo">The IMO number of the vessel.</param>
    /// <param name="name">The name of the vessel.</param>
    /// <returns>The serialized response.</returns>
    public static byte[] VesselsResponse(string imo, string name) => Bytes(_ => Embedded(_, 1, Bytes(vessel =>
    {
        Text(vessel, 1, imo);
        Text(vessel, 2, name);
    })));

    /// <summary>
    /// A set with a 'spectrum.Resolver' service that has no methods.
    /// </summary>
    /// <returns>The serialized set.</returns>
    public static byte[] ServiceWithoutMethods() => Bytes(_ => Embedded(_, 1, Bytes(file =>
    {
        Text(file, 1, "spectrum.proto");
        Text(file, 2, "spectrum");
        Embedded(file, 6, Bytes(service => Text(service, 1, "Resolver")));
    })));

    /// <summary>
    /// A set whose only file imports a file the set does not carry.
    /// </summary>
    /// <param name="missing">The name of the file that is imported and missing.</param>
    /// <returns>The serialized set.</returns>
    public static byte[] ImportingAMissingFile(string missing) => Bytes(_ => Embedded(_, 1, Bytes(file =>
    {
        Text(file, 1, "spectrum.proto");
        Text(file, 2, "spectrum");
        Text(file, 3, missing);
    })));

    static byte[] Field(string name, int number, int label, int type, string? typeName = null) =>
        Bytes(_ =>
        {
            Text(_, 1, name);
            Number(_, 3, number);
            Number(_, 4, label);
            Number(_, 5, type);
            if (typeName is not null)
            {
                Text(_, 6, typeName);
            }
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
