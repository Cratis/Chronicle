// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Captures.Engine;
using Cratis.Chronicle.Sinks;

namespace Cratis.Chronicle.ExternalServices.for_ProtobufMessageEncoder.when_encoding;

public class a_customer : Specification
{
    JsonObject _decoded;

    void Because()
    {
        var method = GrpcDescriptorSet.FindMethod(CustomersDescriptorSet.Create(), new GrpcCaptureRoute("customers.Customers", "Put"));

        // The read model names its properties its own way: PascalCase, where the message has snake_case or camelCase fields.
        var customer = JsonNode.Parse("""
            { "Id": "c-1", "Name": "Ada", "Age": 36, "Active": true, "Tags": ["a", "b"], "Address": { "Street": "Main", "City": "Oslo" }, "Balance": 9000000000, "Score": 1.5, "Unknown": "ignored" }
            """)!.AsObject();
        _decoded = ProtobufMessageDecoder.Decode(method.InputType, ProtobufMessageEncoder.Encode(method.InputType, customer));
    }

    [Fact] void should_encode_a_string() => _decoded["name"]!.GetValue<string>().ShouldEqual("Ada");
    [Fact] void should_encode_a_number() => _decoded["age"]!.GetValue<int>().ShouldEqual(36);
    [Fact] void should_encode_a_boolean() => _decoded["active"]!.GetValue<bool>().ShouldBeTrue();
    [Fact] void should_encode_a_repeated_field() => _decoded["tags"]!.AsArray().Select(_ => _!.GetValue<string>()).ShouldEqual(["a", "b"]);
    [Fact] void should_encode_a_nested_message() => _decoded["address"]!["city"]!.GetValue<string>().ShouldEqual("Oslo");
    [Fact] void should_encode_a_number_that_does_not_fit_in_32_bits() => _decoded["balance"]!.GetValue<long>().ShouldEqual(9000000000);
    [Fact] void should_encode_a_double() => _decoded["score"]!.GetValue<double>().ShouldEqual(1.5);
    [Fact] void should_not_encode_what_the_message_has_no_field_for() => _decoded.ContainsKey("unknown").ShouldBeFalse();
}
