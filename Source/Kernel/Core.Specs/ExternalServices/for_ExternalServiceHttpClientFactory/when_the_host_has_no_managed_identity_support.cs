// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.Webhooks;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceHttpClientFactory;

public class when_the_host_has_no_managed_identity_support : given.a_managed_identity_service
{
    Exception _result;

    async Task Because() => _result = await Catch.Exception(async () =>
    {
        var clients = Substitute.For<IHttpClientFactory>();
        clients.CreateClient(Arg.Any<string>()).Returns(_transport);
        _factory = new(clients, Substitute.For<IOAuthClient>(), new ManagedIdentityTokens(), Substitute.For<IExternalServiceSecrets>().PassingThrough());
        using var client = await _factory.Create(_definition);
        await client.GetAsync("https://orders.example/orders");
    });

    [Fact] void should_fail_without_reaching_the_service() => _sent.ShouldBeEmpty();
    [Fact] void should_refuse_it_as_no_operator_approval_exists_on_this_host() => _result.ShouldBeOfExactType<ManagedIdentityExternalServiceNotAllowed>();
}
