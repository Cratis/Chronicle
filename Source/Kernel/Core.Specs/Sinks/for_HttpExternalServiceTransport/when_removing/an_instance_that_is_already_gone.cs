// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;

namespace Cratis.Chronicle.Sinks.for_HttpExternalServiceTransport.when_removing;

public class an_instance_that_is_already_gone : given.a_customers_service
{
    Exception _result;

    void Establish() => _status = HttpStatusCode.NotFound;

    async Task Because() => _result = await Catch.Exception(() => _transport.Remove("DeleteCustomer", "c-1", _call, CancellationToken.None));

    [Fact] void should_not_fail() => _result.ShouldBeNull();
}
