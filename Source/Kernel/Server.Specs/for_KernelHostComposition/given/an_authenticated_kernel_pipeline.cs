// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Claims;
using Cratis.Arc;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Server.Authentication;
using Cratis.Chronicle.Server.Authentication.OpenIddict;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Identities;
using Grpc.AspNetCore.Server;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ProtoBuf.Grpc.Configuration;
using Identity = Cratis.Chronicle.Concepts.Identities.Identity;

namespace Cratis.Chronicle.Server.for_KernelHostComposition.given;

/// <summary>
/// Hosts the Kernel's own registrations with authentication on, in the middleware order Program.cs uses from
/// UseRouting onwards. Arc is deliberately placed before authentication, as it is there. Keep the two in step.
/// </summary>
/// <remarks>
/// The base context supplies the shared key ring, a certificate generated in the temporary folder, and tokens from
/// the real OpenIddict issuer. The storage is a substitute, so a call reaching it proves that an operation ran.
/// </remarks>
public class an_authenticated_kernel_pipeline : Authentication.for_ServiceCollectionExtensions.given.data_protection_access_tokens
{
    protected const string EventStore = "shop";
    protected const string Namespace = "Default";
    protected const string IdentitySubject = "identity-subject";

    protected IStorage _storage;
    protected IIdentityStorage _identities;
    protected GrpcChannel _channel;
    protected string _token;
    protected TestServer _server;
    protected HttpClient _client;
    WebApplication _app;
    string? _matched;

    protected virtual string? EnvironmentName => null;

    async Task Establish()
    {
        _identities = Substitute.For<IIdentityStorage>();
        _identities.GetAll().Returns(Task.FromResult<IEnumerable<Identity>>([new(IdentitySubject, "Jane")]));
        var @namespace = Substitute.For<IEventStoreNamespaceStorage>();
        @namespace.Identities.Returns(_identities);
        var eventStore = Substitute.For<IEventStoreStorage>();
        eventStore.GetNamespace(Arg.Any<EventStoreNamespaceName>()).Returns(@namespace);
        _storage = Substitute.For<IStorage>();
        _storage.HasEventStore(EventStore).Returns(true);
        _storage.GetEventStore(Arg.Any<EventStoreName>()).Returns(eventStore);

        var options = new Configuration.ChronicleOptions
        {
            Storage = new() { Type = StorageType.InMemory },
            EncryptionCertificate = new() { CertificatePath = _certificatePath },
            Authentication = new Configuration.Authentication { Enabled = true }
        };

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = EnvironmentName });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Host.AddCratisArc(ConfigureArc);
        builder.Services
            .AddGrpcServices()
            .AddSingleton(BinderConfiguration.Default)
            .AddChronicleAuthentication(options);
        builder.Services.AddSingleton(Options.Create(options));
        builder.Services.AddSingleton(_issuer.GrainFactory);
        builder.Services.AddSingleton(Substitute.For<ISystemStorage>());
        builder.Services.AddSingleton(_storage);
        ConfigureServices(builder.Services);
        _app = builder.Build();

        // Observes which endpoint routing matched, without taking a place in the order under specification.
        _app.Use(async (context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                _matched = context.GetEndpoint()?.DisplayName;
                LastStatus = (HttpStatusCode)context.Response.StatusCode;
                return Task.CompletedTask;
            });
            await next(context);
        });

        _app.UseRouting();
        _app.UseCratisArc();
        _app.UseMiddleware<GrpcAuthenticationMiddleware>();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.UseMiddleware<CookieAntiforgeryMiddleware>();
        _app.UseWebSockets();
        _app.MapControllers();
        _app.UseMiddleware<UserIdentityMiddleware>();
        _app.MapGrpcServices();
        await _app.StartAsync(TestContext.Current.CancellationToken);

        _server = _app.GetTestServer();
        _server.BaseAddress = new Uri("https://localhost:35000/");
        _client = _server.CreateClient();
        _channel = GrpcChannel.ForAddress(_server.BaseAddress, new GrpcChannelOptions { HttpHandler = _server.CreateHandler() });
        _token = await CreateToken(WellKnownAudiences.Chronicle);
        _storage.ClearReceivedCalls();
    }

    async Task Destroy()
    {
        _channel?.Dispose();
        _client?.Dispose();
        if (_app is not null)
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }

    /// <summary>
    /// Gets the status of the last response that started; a refused WebSocket handshake surfaces it nowhere else.
    /// </summary>
    protected HttpStatusCode LastStatus { get; private set; }

    /// <summary>
    /// Configures Arc the way the Kernel's host does; override to add to it.
    /// </summary>
    /// <param name="options">The host's Arc options.</param>
    protected virtual void ConfigureArc(ArcOptions options) => KernelHostComposition.ConfigureArc(options);

    /// <summary>
    /// Registers dependencies for the kernel service under specification.
    /// </summary>
    /// <param name="services">The host's services.</param>
    protected virtual void ConfigureServices(IServiceCollection services)
    {
    }

    /// <summary>
    /// Gets the authorization declarations on the given members; an undeclared operation has none.
    /// </summary>
    /// <param name="members">The members that make up the operation.</param>
    /// <returns>The names of the declaring attributes.</returns>
    protected static IEnumerable<string> AuthorizationDeclarationsOn(params MemberInfo[] members) =>
        members
            .SelectMany(_ => _.GetCustomAttributes(true))
            .Select(_ => _.GetType())
            .Where(_ => _.Namespace?.Contains("Authorization", StringComparison.Ordinal) is true)
            .Select(_ => _.Name)
            .ToArray();

    /// <summary>
    /// Finds the one endpoint with the name and verb in the table requests are matched against; an unmapped route throws.
    /// </summary>
    /// <param name="name">The endpoint name.</param>
    /// <param name="method">The HTTP verb.</param>
    /// <returns>The mapped endpoint.</returns>
    protected RouteEndpoint MappedEndpoint(string name, HttpMethod method) =>
        Endpoints.Single(_ =>
            _.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName == name &&
            _.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.Contains(method.Method) is true);

    /// <summary>
    /// Finds the one endpoint serving a gRPC operation; an unmapped operation throws.
    /// </summary>
    /// <typeparam name="TContract">The service contract.</typeparam>
    /// <param name="operation">The name of the operation.</param>
    /// <returns>The mapped endpoint.</returns>
    protected RouteEndpoint MappedGrpcEndpoint<TContract>(string operation) =>
        Endpoints.Single(_ =>
            _.Metadata.GetMetadata<GrpcMethodMetadata>() is { } metadata &&
            metadata.ServiceType.IsAssignableTo(typeof(TContract)) &&
            metadata.Method.Name == operation);

    /// <summary>
    /// Gets the display name, holding verb and route, of the endpoint the last request was matched to, and forgets it so that it cannot vouch for the next one.
    /// </summary>
    /// <returns>The display name of the matched endpoint, or null when nothing matched.</returns>
    /// <remarks>Endpoint instances are rebuilt each time the route table is read, so they cannot be compared.</remarks>
    protected string? TakeMatchedEndpoint() => Interlocked.Exchange(ref _matched, null);

    protected async Task<HttpOutcome> Send(RouteEndpoint endpoint, HttpMethod method, string query = "", object? body = null, string? token = null)
    {
        using var request = new HttpRequestMessage(method, $"/{endpoint.RoutePattern.RawText!.TrimStart('/')}{query}");
        if (body is not null) request.Content = JsonContent.Create(body);
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);
        var content = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        return new(response.StatusCode, content, TakeMatchedEndpoint());
    }

    protected string CreateIdentityTicket()
    {
        var scheme = IdentityConstants.BearerScheme;
        var format = _app.Services.GetRequiredService<IOptionsMonitor<BearerTokenOptions>>().Get(scheme).BearerTokenProtector;
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", IdentitySubject)], scheme));
        var properties = new AuthenticationProperties { ExpiresUtc = DateTimeOffset.UtcNow.AddHours(1) };
        return format.Protect(new AuthenticationTicket(principal, properties, scheme));
    }

    IEnumerable<RouteEndpoint> Endpoints => _app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>();

    protected sealed record HttpOutcome(HttpStatusCode Status, string Content, string? Endpoint)
    {
        public string Failure => Status == HttpStatusCode.OK ? string.Empty : $"{Status}: {Content}";
    }
}
