// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Captures.Engine;
using Cratis.Chronicle.Sinks;

namespace Cratis.Chronicle.ExternalServices.for_ProtobufMessageEncoder.when_encoding;

public class a_message_without_values : Specification
{
    byte[] _encoded;

    void Because()
    {
        var method = GrpcDescriptorSet.FindMethod(CustomersDescriptorSet.Create(), new GrpcCaptureRoute("customers.Customers", "Put"));
        _encoded = ProtobufMessageEncoder.Encode(method.InputType, new JsonObject());
    }

    [Fact] void should_encode_nothing() => _encoded.ShouldBeEmpty();
}
