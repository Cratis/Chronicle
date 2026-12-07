// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Server.Authentication.for_ServiceCollectionExtensions.given;
using Grpc.AspNetCore.Server;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Server.Authentication.for_AuthenticationRefusals.given;

public class a_refused_grpc_call : chronicle_authentication_services
{
    protected const string Subject = "subject-marker-690b";
    const string Rpc = "Cratis.Chronicle.Contracts.Clients.ConnectionService/Connect";
    const string PathMarker = "/path-marker-7f3a";

    protected ChronicleAuthenticationServices _authentication;
    readonly RecordingLoggerProvider _logger = new();

    protected IEnumerable<string> Warnings => _logger.Warnings;

    protected void SetUpAuthentication(bool internalAuthority, Action<IServiceCollection>? configure = null) =>
        _authentication = BuildServices(authenticationEnabled: true, useInternalAuthority: internalAuthority, configureServices: services =>
        {
            services.AddRouting();
            services.AddSingleton<ILoggerProvider>(_logger);
            configure?.Invoke(services);
        });

    protected async Task Refuse(string? authorization = null, bool grpc = true)
    {
        await using var scope = _authentication.ServiceProvider.CreateAsyncScope();
        var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        http.Request.Scheme = "https";
        http.Request.Host = new HostString("localhost", 35000);
        http.Request.Path = PathMarker;
        if (grpc)
        {
            var marshaller = Marshallers.Create<object>(_ => [], _ => new object());
            var method = new Method<object, object>(MethodType.ServerStreaming, "Cratis.Chronicle.Contracts.Clients.ConnectionService", "Connect", marshaller, marshaller);
            http.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(new GrpcMethodMetadata(typeof(object), method)), "spec"));
        }

        if (authorization is not null)
        {
            http.Request.Headers.Authorization = authorization;
        }

        var accessor = scope.ServiceProvider.GetService<IHttpContextAccessor>();
        accessor?.HttpContext = http;

        try
        {
            // In production authentication runs the request handlers before the fallback policy authenticates and challenges.
            var pipeline = new ApplicationBuilder(_authentication.ServiceProvider)
                .UseAuthentication()
                .UseAuthorization();
            pipeline.Run(_ => throw new InvalidOperationException("The unauthenticated request reached the endpoint."));
            await pipeline.Build()(http);
        }
        finally
        {
            accessor?.HttpContext = null;
        }
    }

    protected void ExpectWarning(string reason, string? detail = null)
    {
        var message = Warnings.Single();
        message.ShouldContain(Rpc);
        message.ShouldContain(reason);
        if (detail is not null)
        {
            message.ShouldContain(detail);
        }
    }

    protected void ExpectNoRequestData(string token)
    {
        var message = string.Join('\n', Warnings);
        message.ShouldNotContain(token);
        message.ShouldNotContain($"Bearer {token}");
        message.ShouldNotContain(PathMarker);
        message.ShouldNotContain(Subject);
    }

    async Task Destroy() => await _authentication.ServiceProvider.DisposeAsync();

    sealed class RecordingLoggerProvider : ILoggerProvider
    {
        public List<string> Warnings { get; } = [];

        public ILogger CreateLogger(string categoryName) => new RecordingLogger(categoryName == typeof(AuthenticationRefusals).FullName, Warnings);

        public void Dispose()
        {
        }
    }

    sealed class RecordingLogger(bool capturesRefusals, List<string> warnings) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => capturesRefusals && logLevel == LogLevel.Warning;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
            {
                warnings.Add(formatter(state, exception));
            }
        }
    }
}
