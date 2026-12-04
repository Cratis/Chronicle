// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Server.Authentication.for_RefusedCallLogger.given;

public class a_refused_grpc_call : Specification
{
    protected const string Secret = "secret-token-text";
    protected DefaultHttpContext _context;
    protected RecordingLogger _logger;
    protected IAuthorizationMiddlewareResultHandler _inner;
    private protected RefusedCallLogger _handler;
    protected IAuthenticationService _authentication;
    protected RequestDelegate _next;

    void Establish()
    {
        _authentication = Substitute.For<IAuthenticationService>();
        _context = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddSingleton(_authentication).BuildServiceProvider()
        };
        _context.Request.ContentType = "application/grpc";
        _context.Request.Path = "/Cratis.Chronicle.Contracts.Clients.ConnectionService/Connect";
        _logger = new();
        _inner = Substitute.For<IAuthorizationMiddlewareResultHandler>();
        _next = Substitute.For<RequestDelegate>();
        _handler = new(_logger, TimeProvider.System, _inner);
    }

    protected void Authentication(AuthenticateResult result) =>
        _authentication.AuthenticateAsync(Arg.Any<HttpContext>(), Arg.Any<string>()).Returns(result);

    protected Task Challenge() => _handler.HandleAsync(_next, _context, new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build(), PolicyAuthorizationResult.Challenge());

    protected string Reason => _logger.Messages.Single();

    public sealed class RecordingLogger : ILogger<RefusedCallLogger>
    {
        public ConcurrentQueue<string> Messages { get; } = new();

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Messages.Enqueue($"{logLevel}: {formatter(state, exception)}");
    }
}
