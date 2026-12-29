// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Sinks.for_HttpExternalServiceTransport.when_upserting;

public class an_operation_without_a_body : given.a_customers_service
{
    async Task Because() => await _transport.Upsert("PostCustomer", "c-1", new JsonObject { ["Name"] = "Ada" }, _call, CancellationToken.None);

    [Fact] void should_send_no_body() => _body.ShouldBeNull();
}
