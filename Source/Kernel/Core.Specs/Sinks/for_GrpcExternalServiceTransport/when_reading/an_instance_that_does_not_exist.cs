// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Sinks.for_GrpcExternalServiceTransport.when_reading;

public class an_instance_that_does_not_exist : given.a_customers_service
{
    JsonObject _result;

    /// <summary>
    /// gRPC status 5 is NotFound.
    /// </summary>
    void Establish() => _status = "5";

    async Task Because() => _result = await _transport.Read("Get", "c-1", _call, CancellationToken.None);

    [Fact] void should_return_no_state() => _result.ShouldBeNull();
}
