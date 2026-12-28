// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Sinks.for_HttpExternalServiceTransport.when_upserting;

public class a_customer : given.a_customers_service
{
    async Task Because() => await _transport.Upsert("PutCustomer", "c 1/x", new JsonObject { ["Name"] = "Ada" }, _call, CancellationToken.None);

    [Fact] void should_use_the_method_of_the_operation() => _request.Method.ShouldEqual(HttpMethod.Put);
    [Fact] void should_put_the_escaped_key_in_the_route() => _request.RequestUri.AbsoluteUri.ShouldEqual("https://customers.example/customers/c%201%2Fx");
    [Fact] void should_send_the_read_model_as_json() => _body.ShouldEqual("{\"Name\":\"Ada\"}");
    [Fact] void should_send_the_idempotency_key() => _request.Headers.GetValues("Idempotency-Key").Single().ShouldEqual("idem-1");
    [Fact] void should_send_the_correlation_id() => _request.Headers.GetValues("X-Correlation-Id").Single().ShouldEqual("corr-1");
    [Fact] void should_send_the_headers_of_the_operation() => _request.Headers.GetValues("X-Tenant").Single().ShouldEqual("acme");
}
