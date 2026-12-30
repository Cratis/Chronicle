// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Identities;
using Microsoft.AspNetCore.Routing;

namespace Cratis.Chronicle.Server.for_KernelHostComposition.when_authentication_is_required_by_default;

public class and_an_undeclared_kernel_query_is_called_over_http : given.an_authenticated_kernel_pipeline_requiring_authentication_by_default
{
    const string Query = $"?eventStore={EventStore}&namespace={Namespace}";
    RouteEndpoint _endpoint;
    HttpOutcome _anonymous;
    int _storageCallsWhenAnonymous;
    HttpOutcome _authenticated;
    HttpOutcome _identityTicketCaller;

    void Establish() => _endpoint = MappedEndpoint($"Execute{typeof(IdentityDetails).FullName}.{nameof(IdentityDetails.GetIdentities)}", HttpMethod.Get);

    async Task Because()
    {
        _anonymous = await Send(_endpoint, HttpMethod.Get, Query);
        _storageCallsWhenAnonymous = _storage.ReceivedCalls().Count();
        _authenticated = await Send(_endpoint, HttpMethod.Get, Query, token: _token);
        _identityTicketCaller = await Send(_endpoint, HttpMethod.Get, Query, token: CreateIdentityTicket());
    }

    [Fact] void should_have_the_setting_on() => _arc.RequireAuthenticationByDefault.ShouldEqual(true);
    [Fact] void should_match_the_mapped_query_for_the_anonymous_caller() => _anonymous.Endpoint.ShouldEqual(_endpoint.DisplayName);
    [Fact] void should_refuse_the_anonymous_caller_as_unauthenticated() => _anonymous.Status.ShouldEqual(HttpStatusCode.Unauthorized);
    [Fact] void should_not_run_the_query_for_the_anonymous_caller() => _storageCallsWhenAnonymous.ShouldEqual(0);
    [Fact] void should_not_disclose_identities_to_the_anonymous_caller() => _anonymous.Content.Contains(IdentitySubject).ShouldBeFalse();
    [Fact] void should_return_the_identities_to_the_authenticated_caller() => _authenticated.Content.Contains(IdentitySubject).ShouldBeTrue();
    [Fact] void should_return_the_identities_to_the_identity_ticket_caller() => _identityTicketCaller.Content.Contains(IdentitySubject).ShouldBeTrue();
}
