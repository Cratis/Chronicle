// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias GoogleProtobuf;

using System.Text.Json.Nodes;
using GoogleProtobuf::Google.Protobuf;
using GoogleProtobuf::Google.Protobuf.WellKnownTypes;

namespace Cratis.Chronicle.Captures.Engine.for_ProtobufMessageDecoder.when_decoding;

public class a_message_with_repeated_messages_and_enums : Specification
{
    JsonObject _result;

    void Because()
    {
        var api = new Api { Name = "spectrum.Parameters", Version = "v1", Syntax = Syntax.Proto3 };
        api.Methods.Add(new Method { Name = "Find", RequestStreaming = false, ResponseStreaming = true });
        api.Methods.Add(new Method { Name = "Stream", ResponseStreaming = true });
        _result = ProtobufMessageDecoder.Decode(Api.Descriptor, api.ToByteArray());
    }

    [Fact] void should_have_the_string_field() => _result["name"]!.GetValue<string>().ShouldEqual("spectrum.Parameters");
    [Fact] void should_have_the_enum_by_name() => _result["syntax"]!.GetValue<string>().ShouldEqual("SYNTAX_PROTO3");
    [Fact] void should_have_every_repeated_message() => _result["methods"]!.AsArray().Count.ShouldEqual(2);
    [Fact] void should_have_the_fields_of_a_repeated_message() => _result["methods"]![0]!["name"]!.GetValue<string>().ShouldEqual("Find");
    [Fact] void should_have_the_boolean_of_a_repeated_message() => _result["methods"]![1]!["response_streaming"]!.GetValue<bool>().ShouldBeTrue();
}
