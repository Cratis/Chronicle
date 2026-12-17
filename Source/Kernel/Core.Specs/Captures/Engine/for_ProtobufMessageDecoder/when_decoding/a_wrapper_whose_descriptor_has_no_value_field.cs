// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias GoogleProtobuf;

using System.Text.Json.Nodes;
using GoogleProtobuf::Google.Protobuf;
using GoogleProtobuf::Google.Protobuf.Reflection;

namespace Cratis.Chronicle.Captures.Engine.for_ProtobufMessageDecoder.when_decoding;

public class a_wrapper_whose_descriptor_has_no_value_field : Specification
{
    JsonObject _result;

    void Because()
    {
        // A service can describe a message named like a wrapper without the wrapper's value field.
        var wrappers = new FileDescriptorProto
        {
            Name = "spectrum/wrappers.proto",
            Package = "google.protobuf",
            Syntax = "proto3",
            MessageType = { new DescriptorProto { Name = "BoolValue" } }
        };
        var probe = new FileDescriptorProto
        {
            Name = "spectrum/probe.proto",
            Package = "spectrum",
            Syntax = "proto3",
            Dependency = { "spectrum/wrappers.proto" },
            MessageType =
            {
                new DescriptorProto
                {
                    Name = "Probe",
                    Field =
                    {
                        new FieldDescriptorProto
                        {
                            Name = "flag",
                            Number = 1,
                            Label = FieldDescriptorProto.Types.Label.Optional,
                            Type = FieldDescriptorProto.Types.Type.Message,
                            TypeName = ".google.protobuf.BoolValue"
                        }
                    }
                }
            }
        };
        var descriptor = FileDescriptor.BuildFromByteStrings([wrappers.ToByteString(), probe.ToByteString()])[^1].MessageTypes[0];
        _result = ProtobufMessageDecoder.Decode(descriptor, new byte[] { 0x0A, 0x02, 0x08, 0x01 });
    }

    [Fact] void should_read_it_as_null() => _result["flag"].ShouldBeNull();
    [Fact] void should_keep_the_property() => _result.ContainsKey("flag").ShouldBeTrue();
}
