// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sinks.for_HttpExternalServiceTransport.when_building_requests_with_secrets;

public class a_removal : given.a_service_with_secrets
{
    async Task Because()
    {
        StoreTheSecrets();
        await _transport.Remove("Delete", "c-1", _call, CancellationToken.None);
    }

    [Fact] void should_send_the_header_from_the_secret() => _request.Headers.GetValues("X-Api-Key").Single().ShouldEqual(HeaderSecretValue);
    [Fact] void should_send_no_body() => _body.ShouldBeNull();
}
