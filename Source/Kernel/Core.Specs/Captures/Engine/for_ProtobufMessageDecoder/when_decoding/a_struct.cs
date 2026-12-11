// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias GoogleProtobuf;

using System.Text.Json.Nodes;
using GoogleProtobuf::Google.Protobuf;
using GoogleProtobuf::Google.Protobuf.WellKnownTypes;

namespace Cratis.Chronicle.Captures.Engine.for_ProtobufMessageDecoder.when_decoding;

public class a_struct : Specification
{
    JsonObject _result;

    void Because()
    {
        var value = new Struct();
        value.Fields["imo"] = Value.ForString("1000002");
        value.Fields["scale"] = Value.ForNumber(1.5);
        value.Fields["required"] = Value.ForBool(true);
        value.Fields["nothing"] = Value.ForNull();
        value.Fields["tags"] = Value.ForList(Value.ForString("a"), Value.ForString("b"));
        value.Fields["nested"] = Value.ForStruct(new Struct { Fields = { ["deep"] = Value.ForNumber(2) } });
        _result = ProtobufMessageDecoder.Decode(Struct.Descriptor, value.ToByteArray());
    }

    [Fact] void should_have_the_string() => _result["imo"]!.GetValue<string>().ShouldEqual("1000002");
    [Fact] void should_have_the_number() => _result["scale"]!.GetValue<double>().ShouldEqual(1.5);
    [Fact] void should_have_the_boolean() => _result["required"]!.GetValue<bool>().ShouldBeTrue();
    [Fact] void should_have_the_null() => _result.ContainsKey("nothing").ShouldBeTrue();
    [Fact] void should_have_the_list() => _result["tags"]!.AsArray().Count.ShouldEqual(2);
    [Fact] void should_have_the_nested_struct() => _result["nested"]!["deep"]!.GetValue<double>().ShouldEqual(2);
}
