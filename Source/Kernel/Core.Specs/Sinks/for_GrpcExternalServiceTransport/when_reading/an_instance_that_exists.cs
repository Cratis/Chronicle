// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Captures.Engine;

namespace Cratis.Chronicle.Sinks.for_GrpcExternalServiceTransport.when_reading;

public class an_instance_that_exists : given.a_customers_service
{
    JsonObject _result;
    JsonObject _sentKey;

    void Establish() => _response = CustomersDescriptorSet.Customer("c-1", "Ada", 36);

    async Task Because()
    {
        _result = await _transport.Read("Get", "c-1", _call, CancellationToken.None);
        var method = GrpcDescriptorSet.FindMethod(CustomersDescriptorSet.Create(), new GrpcCaptureRoute("customers.Customers", "Get"));
        _sentKey = ProtobufMessageDecoder.Decode(method.InputType, _messages.Single());
    }

    [Fact] void should_send_the_key_in_the_key_field() => _sentKey["id"]!.GetValue<string>().ShouldEqual("c-1");
    [Fact] void should_return_the_state() => _result["name"]!.GetValue<string>().ShouldEqual("Ada");
}
