// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Captures.Engine;

namespace Cratis.Chronicle.Sinks.for_GrpcExternalServiceTransport.when_upserting;

public class a_read_model_in_a_field_of_the_message : given.a_customers_service
{
    JsonObject _sent;

    async Task Because()
    {
        await _transport.Upsert("PutWrapped", "c-1", new JsonObject { ["Name"] = "Ada" }, _call, CancellationToken.None);
        var method = GrpcDescriptorSet.FindMethod(CustomersDescriptorSet.Create(), new GrpcCaptureRoute("customers.Customers", "PutWrapped"));
        _sent = ProtobufMessageDecoder.Decode(method.InputType, _messages.Single());
    }

    [Fact] void should_send_the_key_in_the_key_field() => _sent["id"]!.GetValue<string>().ShouldEqual("c-1");
    [Fact] void should_send_the_read_model_in_the_body_field() => _sent["customer"]!["name"]!.GetValue<string>().ShouldEqual("Ada");
}
