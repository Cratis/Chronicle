// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Cratis.Arc;
using Cratis.Arc.Commands;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Identities;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Identity = Cratis.Chronicle.Concepts.Identities.Identity;
using KernelEventStoreName = Cratis.Chronicle.Concepts.EventStoreName;
using KernelNamespaceName = Cratis.Chronicle.Concepts.EventStoreNamespaceName;

namespace Cratis.Chronicle.XUnit.Integration.for_ChronicleOrleansInProcessWebApplicationFactory.given;

/// <summary>
/// The in-process test host with the authentication default on, serving every Arc command over HTTP.
/// </summary>
/// <remarks>
/// Requests go straight into a pipeline over the host's services, because starting the host would start the silo.
/// </remarks>
public class commands_served_over_http_requiring_authentication_by_default : Specification
{
    protected const string EventStore = "shop";
    protected const string Namespace = "Default";
    protected const string IdentitySubject = "identity-subject";

    protected IIdentityStorage _identities;
    protected UndeclaredApplicationCommandRuns _runs;
    a_build_only_factory _factory;
    IHost _host;
    RequestDelegate _pipeline;
    RouteEndpoint[] _endpoints;

    void Establish()
    {
        _identities = Substitute.For<IIdentityStorage>();
        _identities.GetAll().Returns(Task.FromResult<IEnumerable<Identity>>([new(IdentitySubject, "Jane")]));
        var storage = Substitute.For<IStorage>();
        storage.HasEventStore(Arg.Any<KernelEventStoreName>()).Returns(true);
        storage.GetEventStore(Arg.Any<KernelEventStoreName>()).GetNamespace(Arg.Any<KernelNamespaceName>()).Identities.Returns(_identities);
        _runs = new();
        _factory = new(services => services.AddSingleton(TimeProvider.System));
        _host = _factory.BuildHost(services => services
            .Configure<ArcOptions>(_ => _.RequireAuthenticationByDefault = true)
            .AddSingleton(Substitute.For<IGrainFactory>())
            .AddSingleton(storage)
            .AddSingleton(_runs));

        var app = new ApplicationBuilder(_host.Services);
        app.UseRouting();
        app.UseEndpoints(endpoints =>
        {
            new AspNetCoreEndpointMapper(endpoints).MapCommandEndpoints(endpoints.ServiceProvider);
            _endpoints = endpoints.DataSources.SelectMany(_ => _.Endpoints).OfType<RouteEndpoint>().ToArray();
        });
        _pipeline = app.Build();
    }

    protected async Task<HttpStatusCode> Post(Type command, object body, ClaimsPrincipal? caller = null)
    {
        var endpoint = _endpoints.Single(_ => _.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName == $"Execute{command.FullName}");
        await using var scope = _host.Services.CreateAsyncScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Request.Method = HttpMethods.Post;
        context.Request.Path = $"/{endpoint.RoutePattern.RawText!.TrimStart('/')}";
        context.Request.ContentType = "application/json";
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(body)));
        context.Response.Body = new MemoryStream();
        if (caller is not null)
        {
            context.User = caller;
        }

        await _pipeline(context);
        return (HttpStatusCode)context.Response.StatusCode;
    }

    void Destroy()
    {
        _host?.Dispose();
        _factory?.Dispose();
    }
}
