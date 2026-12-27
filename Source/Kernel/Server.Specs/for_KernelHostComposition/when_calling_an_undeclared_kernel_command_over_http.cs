// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Identities;
using Microsoft.AspNetCore.Routing;

namespace Cratis.Chronicle.Server.for_KernelHostComposition;

public class when_calling_an_undeclared_kernel_command_over_http : given.an_authenticated_kernel_pipeline
{
    RouteEndpoint _endpoint;
    HttpOutcome _anonymous;
    int _storageCallsWhenAnonymous;
    HttpOutcome _authenticated;

    void Establish() => _endpoint = MappedEndpoint($"Execute{typeof(RenameIdentity).FullName}", HttpMethod.Post);

    async Task Because()
    {
        var body = new { eventStore = EventStore, @namespace = Namespace, subject = IdentitySubject, name = "Renamed" };
        _anonymous = await Send(_endpoint, HttpMethod.Post, body: body);
        _storageCallsWhenAnonymous = _storage.ReceivedCalls().Count();
        _authenticated = await Send(_endpoint, HttpMethod.Post, body: body, token: _token);
    }

    [Fact] void should_call_an_operation_without_an_authorization_declaration() => AuthorizationDeclarationsOn(typeof(RenameIdentity), typeof(RenameIdentity).GetMethod(nameof(RenameIdentity.Handle))!).ShouldBeEmpty();
    [Fact] void should_match_the_mapped_command_for_the_anonymous_caller() => _anonymous.Endpoint.ShouldEqual(_endpoint.DisplayName);
    [Fact] void should_refuse_the_anonymous_caller_as_unauthenticated() => _anonymous.Status.ShouldEqual(HttpStatusCode.Unauthorized);
    [Fact] void should_not_run_the_command_for_the_anonymous_caller() => _storageCallsWhenAnonymous.ShouldEqual(0);
    [Fact] void should_match_the_mapped_command_for_the_authenticated_caller() => _authenticated.Endpoint.ShouldEqual(_endpoint.DisplayName);
    [Fact] void should_accept_the_authenticated_caller() => _authenticated.Failure.ShouldEqual(string.Empty);
    [Fact] void should_run_the_command_for_the_authenticated_caller() => _identities.Received(1).Rename(IdentitySubject, "Renamed");
}
