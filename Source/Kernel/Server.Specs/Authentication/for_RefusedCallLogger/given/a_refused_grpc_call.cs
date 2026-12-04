// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Security.Claims;
using Cratis.Chronicle.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Server.Authentication.for_RefusedCallLogger.given;

public class a_refused_grpc_call : Specification
{
    protected const string Secret = "secret-token-text";
    protected const string Email = "alice@example.com";
    protected DefaultHttpContext _context;
    protected RecordingLogger _logger;
    private protected RefusalLogThrottle _throttle;
    protected IAuthorizationMiddlewareResultHandler _inner;
    private protected RefusedCallLogger _handler;
    protected RequestDelegate _next;

    void Establish()
    {
        _context = new DefaultHttpContext();
        _context.Request.ContentType = "application/grpc";
        _context.Request.Path = "/Cratis.Chronicle.Contracts.Clients.ConnectionService/Connect";
        _logger = new();
        _throttle = new();
        _inner = Substitute.For<IAuthorizationMiddlewareResultHandler>();
        _next = Substitute.For<RequestDelegate>();
        _handler = new(_logger, TimeProvider.System, _throttle, _inner);
    }

    protected Task Challenge() => _handler.HandleAsync(_next, _context, Policy(), PolicyAuthorizationResult.Challenge());

    protected Task Forbid() => _handler.HandleAsync(_next, _context, Policy(), PolicyAuthorizationResult.Forbid());

    protected void SignIn(string subject) =>
        _context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", subject)], "test"));

    protected string Reason => _logger.Messages.Single();

    protected bool InnerCalled => _inner.ReceivedCalls().Count() == 1;

    static AuthorizationPolicy Policy() => new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();

    public sealed class RecordingLogger : ILogger<RefusedCallLogger>
    {
        public ConcurrentQueue<string> Messages { get; } = new();

        public bool Throw { get; set; }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (Throw) throw new InvalidOperationException("logging failed");
            Messages.Enqueue($"{logLevel}: {formatter(state, exception)} {exception}");
        }
    }
}
