// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sinks.for_GrpcExternalServiceTransport.when_upserting;

public class and_the_service_refuses : given.a_customers_service
{
    Exception _result;

    /// <summary>
    /// gRPC status 14 is Unavailable.
    /// </summary>
    void Establish() => _status = "14";

    async Task Because() => _result = await Catch.Exception(() => _transport.Upsert("Put", "c-1", new System.Text.Json.Nodes.JsonObject(), _call, CancellationToken.None));

    [Fact] void should_fail_the_call() => _result.ShouldBeOfExactType<ExternalServiceCallFailed>();
}
