// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.Webhooks.Validation;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceHttpClientFactory;

public class when_managed_identity_is_not_approved : given.a_managed_identity_service
{
    Exception _result;

    void Establish() => _policy.CheckManagedIdentity(Arg.Any<Concepts.Security.ManagedIdentityAuthorization>(), Arg.Any<string>(), Arg.Any<Concepts.EventStoreName?>()).Returns(new WebhookTargetValidation(false, "no"));

    async Task Because()
    {
        using var client = await _factory.Create(_definition);
        _result = await Catch.Exception(() => client.GetAsync("https://orders.example/orders"));
    }

    [Fact] void should_refuse_to_send() => _result.ShouldBeOfExactType<ManagedIdentityExternalServiceNotAllowed>();
    [Fact] void should_not_acquire_a_token() => _tokens.DidNotReceiveWithAnyArgs().AcquireToken(default!, default);
    [Fact] void should_not_reach_the_service() => _sent.ShouldBeEmpty();
}
