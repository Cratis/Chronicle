// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Google.Protobuf.Reflection;

namespace Cratis.Chronicle.Compatibility.for_WireContractReader.when_reading_a_proto3_optional_field;

public class and_the_other_peer_uses_implicit_presence : Specification
{
    WireContract _implicitPresence;
    FileDescriptorSet _explicitPresence;
    WireContract _result;

    void Establish()
    {
        _implicitPresence = WireContractReader.Read(DescribeRequest(explicitPresence: false));
        _explicitPresence = DescribeRequest(explicitPresence: true);
    }

    void Because() => _result = WireContractReader.Read(_explicitPresence);

    [Fact] void should_be_compatible_with_the_peer_using_implicit_presence() =>
        WireCompatibilityChecker.Check(_implicitPresence, _result).Incompatibilities.ShouldBeEmpty();

    [Fact] void should_still_accept_the_peer_in_the_other_direction() =>
        WireCompatibilityChecker.Check(_result, _implicitPresence).Incompatibilities.ShouldBeEmpty();

    static FileDescriptorSet DescribeRequest(bool explicitPresence)
    {
        var field = new FieldDescriptorProto
        {
            Name = "mutation_epoch",
            Number = 8,
            type = FieldDescriptorProto.Type.TypeUint64,
            label = FieldDescriptorProto.Label.LabelOptional
        };
        var message = new DescriptorProto { Name = "Request" };
        message.Fields.Add(field);
        if (explicitPresence)
        {
            message.OneofDecls.Add(new OneofDescriptorProto { Name = "_mutation_epoch" });
            field.OneofIndex = 0;
            field.Proto3Optional = true;
        }

        var file = new FileDescriptorProto { Name = "request.proto", Package = "example", Syntax = "proto3" };
        file.MessageTypes.Add(message);
        var set = new FileDescriptorSet();
        set.Files.Add(file);
        return set;
    }
}
