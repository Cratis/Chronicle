// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Tools.ProtoGenerator.for_DescriptorSetWriter.when_writing.given;
using Google.Protobuf.Reflection;
using ProtoBuf.Reflection;

namespace Cratis.Chronicle.Tools.ProtoGenerator.for_DescriptorSetWriter;

public class when_building_a_descriptor_set_with_proto3_optional_fields : a_proto_directory
{
    const string Schema = """
        syntax = "proto3";

        message Example {
            optional uint64 X = 1;
            oneof choice {
                string name = 2;
                int32 count = 3;
            }
            message Nested {
                optional bool enabled = 1;
            }
        }
        """;

    FieldDescriptorProto _parsedOptional;
    string _parsedOneofName;
    DescriptorProto _message;
    Error[] _errors;

    void Establish()
    {
        File.WriteAllText(_protoPath, Schema);
        var parsed = new FileDescriptorSet();
        parsed.AddImportPath(_outputDirectory);
        parsed.Add(Path.GetFileName(_protoPath), includeInOutput: true);
        parsed.Process();
        parsed.GetErrors().ShouldBeEmpty();
        var message = parsed.Files.Single().MessageTypes.Single();
        _parsedOptional = message.Fields.Single(_ => _.Number == 1);
        _parsedOneofName = _parsedOptional.ShouldSerializeOneofIndex() && _parsedOptional.OneofIndex < message.OneofDecls.Count
            ? message.OneofDecls[_parsedOptional.OneofIndex].Name
            : null;
    }

    void Because()
    {
        var (set, errors) = DescriptorSetWriter.Build(_outputDirectory);
        _errors = errors;
        _message = set.Files.Single().MessageTypes.Single();
    }

    [Fact] void should_accept_the_proto3_optional_syntax() => _errors.ShouldBeEmpty();
    [Fact] void should_normalize_a_field_the_parser_marked_optional() => _parsedOptional.Proto3Optional.ShouldBeTrue();
    [Fact] void should_normalize_the_synthetic_oneof_created_by_the_parser() => _parsedOneofName.ShouldEqual("_X");
    [Fact] void should_not_carry_proto3_optional_in_the_handshake() => _message.Fields.Single(_ => _.Number == 1).ShouldSerializeProto3Optional().ShouldBeFalse();
    [Fact] void should_not_put_the_optional_field_in_a_oneof() => _message.Fields.Single(_ => _.Number == 1).ShouldSerializeOneofIndex().ShouldBeFalse();
    [Fact] void should_keep_the_real_oneof() => _message.OneofDecls.Single().Name.ShouldEqual("choice");
    [Fact] void should_keep_real_oneof_members_in_their_group() =>
        _message.Fields.Where(_ => _.ShouldSerializeOneofIndex() && _.OneofIndex == 0).Select(_ => _.Number).ShouldContainOnly([2, 3]);

    [Fact] void should_remove_synthetic_oneofs_from_nested_messages() => _message.NestedTypes.Single().OneofDecls.ShouldBeEmpty();
    [Fact] void should_remove_presence_metadata_from_nested_fields() => _message.NestedTypes.Single().Fields.Single().ShouldSerializeProto3Optional().ShouldBeFalse();
}
