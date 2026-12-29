// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Captures.Engine;

namespace Cratis.Chronicle.Sinks.for_HttpExternalServiceTransport.when_upserting;

public class a_route_that_leaves_the_service : given.a_customers_service
{
    Exception _result;

    protected override string Route => "https://elsewhere.example/customers/{key}";

    async Task Because() => _result = await Catch.Exception(() => _transport.Upsert("PutCustomer", "c-1", new JsonObject(), _call, CancellationToken.None));

    [Fact] void should_refuse_it() => _result.ShouldBeOfExactType<CaptureRouteOutsideExternalService>();
    [Fact] void should_not_call_the_other_host() => (_request is null).ShouldBeTrue();
}
