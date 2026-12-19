// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias GoogleProtobuf;

using System.Text.Json.Nodes;
using GoogleProtobuf::Google.Protobuf;
using GoogleProtobuf::Google.Protobuf.Reflection;
using GoogleProtobuf::Google.Protobuf.WellKnownTypes;

namespace Cratis.Chronicle.Captures.Engine.for_ProtobufMessageDecoder.when_decoding;

public class a_message_with_wrappers : Specification
{
    JsonObject _result;

    void Because()
    {
        var file = new FileDescriptorProto
        {
            Name = "probe.proto",
            Package = "spectrum",
            Syntax = "proto3",
            Dependency = { "google/protobuf/wrappers.proto" },
            MessageType =
            {
                new DescriptorProto
                {
                    Name = "Probe",
                    Field =
                    {
                        Wrapper("flag", 1, "BoolValue"),
                        Wrapper("missing", 2, "BoolValue"),
                        Wrapper("count", 3, "Int64Value"),
                        Wrapper("name", 4, "StringValue"),
                        Wrapper("set", 5, "BoolValue")
                    }
                }
            }
        };
        var descriptor = FileDescriptor.BuildFromByteStrings([WrappersReflection.Descriptor.SerializedData, file.ToByteString()])[^1].MessageTypes[0];

        // 'flag', 'count' and 'name' are present but hold their defaults, so their bodies are empty; 'set' holds true.
        var set = new BoolValue { Value = true }.ToByteArray();
        byte[] payload = [0x0A, 0x00, 0x1A, 0x00, 0x22, 0x00, 0x2A, (byte)set.Length, .. set];
        _result = ProtobufMessageDecoder.Decode(descriptor, payload);
    }

    [Fact] void should_read_a_present_empty_boolean_as_false() => _result["flag"]!.GetValue<bool>().ShouldBeFalse();
    [Fact] void should_read_a_present_empty_number_as_zero() => _result["count"]!.GetValue<long>().ShouldEqual(0L);
    [Fact] void should_read_a_present_empty_string_as_empty() => _result["name"]!.GetValue<string>().ShouldEqual(string.Empty);
    [Fact] void should_leave_an_absent_wrapper_absent() => _result.ContainsKey("missing").ShouldBeFalse();
    [Fact] void should_read_an_encoded_value() => _result["set"]!.GetValue<bool>().ShouldBeTrue();

    static FieldDescriptorProto Wrapper(string name, int number, string type) => new()
    {
        Name = name,
        Number = number,
        Label = FieldDescriptorProto.Types.Label.Optional,
        Type = FieldDescriptorProto.Types.Type.Message,
        TypeName = $".google.protobuf.{type}"
    };
}
