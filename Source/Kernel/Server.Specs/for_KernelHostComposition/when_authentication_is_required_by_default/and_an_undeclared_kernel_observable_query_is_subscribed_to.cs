// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Namespaces;

namespace Cratis.Chronicle.Server.for_KernelHostComposition.when_authentication_is_required_by_default;

public class and_an_undeclared_kernel_observable_query_is_subscribed_to : given.a_kernel_observable_query
{
    [Fact] void should_have_the_setting_on() => _arc.RequireAuthenticationByDefault.ShouldEqual(true);
    [Fact] void should_subscribe_to_a_query_without_an_authorization_declaration() => AuthorizationDeclarationsOn(typeof(NamespaceNames), typeof(NamespaceNames).GetMethod(nameof(NamespaceNames.ObserveNamespaces))!).ShouldBeEmpty();

    [Theory]
    [InlineData(SubscriptionRoute.QueryEndpointWebSocket, "Unauthorized")]
    [InlineData(SubscriptionRoute.QueryEndpointSse, "Unauthorized")]
    [InlineData(SubscriptionRoute.QueryMethodEndpointSse, "Unauthorized")]
    [InlineData(SubscriptionRoute.HubWebSocket, "Unauthorized")]
    [InlineData(SubscriptionRoute.HubSse, "Unauthorized")]
    [InlineData(SubscriptionRoute.Grpc, "Unauthenticated")]
    async Task should_refuse_the_anonymous_caller_without_running_the_query(SubscriptionRoute route, string refusal)
    {
        var outcome = await Subscribe(route);

        outcome.Answer.ShouldEqual(refusal);
        outcome.Endpoint.ShouldEqual(EndpointFor(route).DisplayName);
        outcome.Received.Contains(ObservedNamespace).ShouldBeFalse();
        _storage.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(SubscriptionRoute.QueryEndpointWebSocket)]
    [InlineData(SubscriptionRoute.QueryEndpointSse)]
    [InlineData(SubscriptionRoute.QueryMethodEndpointSse)]
    [InlineData(SubscriptionRoute.HubWebSocket)]
    [InlineData(SubscriptionRoute.HubSse)]
    [InlineData(SubscriptionRoute.Grpc)]
    async Task should_send_the_namespaces_to_the_authenticated_caller(SubscriptionRoute route)
    {
        var outcome = await Subscribe(route, _token);

        outcome.Received.Contains(ObservedNamespace).ShouldBeTrue();
        outcome.Endpoint.ShouldEqual(EndpointFor(route).DisplayName);
    }

    [Fact]
    async Task should_send_the_namespaces_to_the_identity_ticket_caller_over_the_hub()
    {
        var outcome = await Subscribe(SubscriptionRoute.HubWebSocket, CreateIdentityTicket());

        outcome.Received.Contains(ObservedNamespace).ShouldBeTrue();
    }
}
