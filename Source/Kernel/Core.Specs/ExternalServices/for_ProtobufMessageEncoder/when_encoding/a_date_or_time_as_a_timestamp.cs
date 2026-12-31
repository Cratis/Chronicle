// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Captures.Engine;
using Cratis.Chronicle.Sinks;

namespace Cratis.Chronicle.ExternalServices.for_ProtobufMessageEncoder.when_encoding;

public class a_date_or_time_as_a_timestamp : Specification
{
    [Theory]
    [InlineData("03:04:05", "0001-01-01T03:04:05.0000000Z")]
    [InlineData("03:04:05.1200000", "0001-01-01T03:04:05.1200000Z")]
    [InlineData("1990-01-02", "1990-01-02T00:00:00.0000000Z")]
    public void should_not_depend_on_the_current_date(string text, string expected)
    {
        var method = GrpcDescriptorSet.FindMethod(CustomersDescriptorSet.Create(), new GrpcCaptureRoute("customers.Customers", "Put"));

        var decoded = ProtobufMessageDecoder.Decode(method.InputType, ProtobufMessageEncoder.Encode(method.InputType, new JsonObject { ["OpensAt"] = text }));

        decoded["opens_at"]!.GetValue<string>().ShouldEqual(expected);
    }
}
