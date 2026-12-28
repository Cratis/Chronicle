// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Sinks.for_HttpExternalServiceTransport.when_upserting;

public class a_service_that_refuses : given.a_customers_service
{
    Exception _result;

    void Establish() => _status = HttpStatusCode.ServiceUnavailable;

    async Task Because() => _result = await Catch.Exception(() => _transport.Upsert("PutCustomer", "c-1", new JsonObject(), _call, CancellationToken.None));

    [Fact] void should_fail_the_call() => _result.ShouldBeOfExactType<ExternalServiceCallFailed>();
    [Fact] void should_say_the_status() => _result.Message.ShouldContain("503");
}
