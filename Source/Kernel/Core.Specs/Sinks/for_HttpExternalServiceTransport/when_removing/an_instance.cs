// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sinks.for_HttpExternalServiceTransport.when_removing;

public class an_instance : given.a_customers_service
{
    async Task Because() => await _transport.Remove("DeleteCustomer", "c-1", _call, CancellationToken.None);

    [Fact] void should_delete() => _request.Method.ShouldEqual(HttpMethod.Delete);
    [Fact] void should_send_the_idempotency_key() => _request.Headers.GetValues("Idempotency-Key").Single().ShouldEqual("idem-1");
}
