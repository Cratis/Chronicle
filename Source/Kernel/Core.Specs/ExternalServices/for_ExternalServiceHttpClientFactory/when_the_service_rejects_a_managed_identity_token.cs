// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceHttpClientFactory;

public class when_the_service_rejects_a_managed_identity_token : given.a_managed_identity_service
{
    void Establish() => _status = HttpStatusCode.Unauthorized;

    async Task Because()
    {
        using var client = await _factory.Create(_definition);
        using var response = await client.GetAsync("https://orders.example/orders");
    }

    [Fact] void should_acquire_a_fresh_token_and_retry_once() => _sent.Count.ShouldEqual(2);
    [Fact] void should_invalidate_the_rejected_token() => _tokens.Received().Invalidate(new Concepts.Security.ManagedIdentityAuthorization("client", "api://orders/.default"), Arg.Any<Observation.Webhooks.AccessTokenInfo>());
}
