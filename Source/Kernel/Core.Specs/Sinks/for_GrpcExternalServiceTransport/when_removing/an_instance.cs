// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Captures.Engine;

namespace Cratis.Chronicle.Sinks.for_GrpcExternalServiceTransport.when_removing;

public class an_instance : given.a_customers_service
{
    JsonObject _sent;

    async Task Because()
    {
        await _transport.Remove("Delete", "c-1", _call, CancellationToken.None);
        var method = GrpcDescriptorSet.FindMethod(CustomersDescriptorSet.Create(), new GrpcCaptureRoute("customers.Customers", "Delete"));
        _sent = ProtobufMessageDecoder.Decode(method.InputType, _messages.Single());
    }

    [Fact] void should_call_the_method() => _paths.ShouldEqual(["/customers.Customers/Delete"]);
    [Fact] void should_send_the_key() => _sent["id"]!.GetValue<string>().ShouldEqual("c-1");
}
