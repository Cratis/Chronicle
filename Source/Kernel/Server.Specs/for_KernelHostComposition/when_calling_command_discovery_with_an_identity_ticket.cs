// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace Cratis.Chronicle.Server.for_KernelHostComposition;

public class when_calling_command_discovery_with_an_identity_ticket : given.an_authenticated_kernel_pipeline
{
    RouteEndpoint _endpoint;
    HttpOutcome _response;

    protected override string EnvironmentName => Environments.Production;

    void Establish() => _endpoint = MappedEndpoint("IntrospectCommands", HttpMethod.Get);

    async Task Because() => _response = await Send(_endpoint, HttpMethod.Get, token: CreateIdentityTicket());

    [Fact] void should_match_the_command_discovery_endpoint() => _response.Endpoint.ShouldEqual(_endpoint.DisplayName);
    [Fact] void should_refuse_the_ticket_as_unauthenticated() => _response.Status.ShouldEqual(HttpStatusCode.Unauthorized);
    [Fact] void should_not_return_the_command_catalog() => _response.Content.ShouldEqual(string.Empty);
}
