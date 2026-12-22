// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Testing.for_KernelArtifactExclusion.given;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Testing.for_KernelArtifactExclusion;

public class when_mapping_endpoints_without_the_chronicle_client : Specification
{
    WebApplication _application;
    RouteEndpoint[] _endpoints;

    void Establish()
    {
        var builder = WebApplication.CreateBuilder();
        builder.AddCratisArc(options => options.GeneratedApis.SegmentsToSkipForRoute = 2);
        builder.Services.AddAuthorizationBuilder().AddPolicy("Application.Required", policy => policy.RequireAuthenticatedUser());
        _application = builder.Build();
    }

    void Because()
    {
        _application.UseCratisArc();
        _endpoints = ((IEndpointRouteBuilder)_application).DataSources.SelectMany(_ => _.Endpoints).OfType<RouteEndpoint>().ToArray();
    }

    [Theory]
    [InlineData(nameof(ApplicationCommand))]
    [InlineData(nameof(ApplicationQuery))]
    public void should_map_the_application_endpoint(string artifactName) => _endpoints
        .Select(_ => _.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName)
        .OfType<string>()
        .ShouldContain(_ => _.Contains(artifactName));

    [Theory]
    [InlineData("api/security/set-initial-admin-password")]
    [InlineData("api/security/get-status")]
    public void should_not_map_the_kernel_endpoint(string route) => _endpoints
        .Select(_ => _.RoutePattern.RawText?.TrimStart('/'))
        .ShouldNotContain(route);

    Task Destroy() => _application.DisposeAsync().AsTask();
}
