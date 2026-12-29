// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Captures.Engine;

namespace Cratis.Chronicle.Sinks.for_GrpcExternalServiceTransport.when_upserting;

public class a_read_model_that_is_the_message : given.a_customers_service
{
    JsonObject _sent;

    async Task Because()
    {
        await _transport.Upsert("Put", "c-1", new JsonObject { ["Name"] = "Ada", ["Age"] = 36 }, _call, CancellationToken.None);
        var method = GrpcDescriptorSet.FindMethod(CustomersDescriptorSet.Create(), new GrpcCaptureRoute("customers.Customers", "Put"));
        _sent = ProtobufMessageDecoder.Decode(method.InputType, _messages.Single());
    }

    [Fact] void should_call_the_method() => _paths.ShouldEqual(["/customers.Customers/Put"]);
    [Fact] void should_send_the_read_model_as_the_message() => _sent["name"]!.GetValue<string>().ShouldEqual("Ada");
    [Fact] void should_send_the_numbers() => _sent["age"]!.GetValue<int>().ShouldEqual(36);
    [Fact] void should_send_the_idempotency_key_as_metadata() => _requests.Single().Headers.GetValues("idempotency-key").Single().ShouldEqual("idem-1");
    [Fact] void should_send_the_correlation_id_as_metadata() => _requests.Single().Headers.GetValues("x-correlation-id").Single().ShouldEqual("corr-1");
}
