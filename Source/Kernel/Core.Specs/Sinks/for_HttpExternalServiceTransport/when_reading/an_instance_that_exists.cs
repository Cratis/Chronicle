// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Sinks.for_HttpExternalServiceTransport.when_reading;

public class an_instance_that_exists : given.a_customers_service
{
    JsonObject _result;

    void Establish() => _response = "{\"name\":\"Ada\",\"age\":36}";

    async Task Because() => _result = await _transport.Read("GetCustomer", "c-1", _call, CancellationToken.None);

    [Fact] void should_get() => _request.Method.ShouldEqual(HttpMethod.Get);
    [Fact] void should_return_the_state() => _result["name"]!.GetValue<string>().ShouldEqual("Ada");
    [Fact] void should_send_no_body() => _body.ShouldBeNull();
}
