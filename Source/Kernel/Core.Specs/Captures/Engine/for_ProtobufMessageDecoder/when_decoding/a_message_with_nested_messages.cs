// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias GoogleProtobuf;

using System.Text.Json.Nodes;
using GoogleProtobuf::Google.Protobuf;
using GoogleProtobuf::Google.Protobuf.WellKnownTypes;

namespace Cratis.Chronicle.Captures.Engine.for_ProtobufMessageDecoder.when_decoding;

public class a_message_with_nested_messages : Specification
{
    JsonObject _result;

    void Because()
    {
        var api = new Api { Name = "x", SourceContext = new SourceContext { FileName = "spectrum.proto" } };
        api.Mixins.Add(new Mixin { Name = "m", Root = "/r" });
        api.Options.Add(new Option { Name = "deprecated", Value = Any.Pack(new BoolValue { Value = true }) });
        _result = ProtobufMessageDecoder.Decode(Api.Descriptor, api.ToByteArray());
    }

    [Fact] void should_have_a_message_field() => _result["source_context"]!["file_name"]!.GetValue<string>().ShouldEqual("spectrum.proto");
    [Fact] void should_have_a_repeated_message() => _result["mixins"]![0]!["root"]!.GetValue<string>().ShouldEqual("/r");
    [Fact] void should_have_a_message_inside_a_repeated_message() => _result["options"]![0]!["name"]!.GetValue<string>().ShouldEqual("deprecated");
}
