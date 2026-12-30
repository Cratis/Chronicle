// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceHttpClientFactory;

public class when_sending_with_managed_identity : given.a_managed_identity_service
{
    async Task Because()
    {
        using var client = await _factory.Create(_definition);
        using var response = await client.GetAsync("https://orders.example/orders");
    }

    [Fact] void should_send_the_acquired_token_as_a_bearer_token() => _authorizations.ShouldEqual(["Bearer workload-token"]);
    [Fact] void should_acquire_the_token_for_the_identity_and_scope_of_the_service() => _tokens.Received(1).AcquireToken(new Concepts.Security.ManagedIdentityAuthorization("client", "api://orders/.default"), Arg.Any<CancellationToken>());
    [Fact] void should_check_the_operator_approval_for_the_service_host() => _policy.Received().CheckManagedIdentity(new Concepts.Security.ManagedIdentityAuthorization("client", "api://orders/.default"), "https://orders.example", Arg.Any<Concepts.EventStoreName?>());
}
