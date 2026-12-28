// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Sinks.for_HttpExternalServiceTransport.when_upserting;

public class an_operation_the_service_does_not_have : given.a_customers_service
{
    Exception _result;

    async Task Because() => _result = await Catch.Exception(() => _transport.Upsert("Nope", "c-1", new JsonObject(), _call, CancellationToken.None));

    [Fact] void should_refuse_it() => _result.ShouldBeOfExactType<ExternalServiceOperationMissing>();
}
