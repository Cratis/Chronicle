// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Server.for_GlobalExceptionHandler.given;

public class a_global_exception_handler : Specification
{
    protected const string SecretMessage = "Connection string for the event store database was rejected";

    internal GlobalExceptionHandler _handler;
    internal RecordingLogger _logger;
    protected DefaultHttpContext _context;
    protected MemoryStream _body;
    protected ServiceProvider _services;
    protected bool _handled;

    void Establish()
    {
        _services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        _logger = new();
        _handler = new(_services.GetRequiredService<IProblemDetailsService>(), _logger);
        _body = new();
        _context = new() { RequestServices = _services };
        _context.Response.Body = _body;
        _context.TraceIdentifier = "the-trace-id";
    }

    protected void ResponseHasStarted()
    {
        var response = Substitute.For<IHttpResponseFeature>();
        response.HasStarted.Returns(true);
        response.StatusCode.Returns(StatusCodes.Status200OK);
        response.Headers.Returns(new HeaderDictionary());
        _context.Features.Set(response);
    }

    protected int LogCallsAt(LogLevel level) => _logger.Levels.Count(logged => logged == level);

    protected string Body() => System.Text.Encoding.UTF8.GetString(_body.ToArray());

    void Destroy()
    {
        _body.Dispose();
        _services.Dispose();
    }

    internal sealed class RecordingLogger : ILogger<GlobalExceptionHandler>
    {
        public List<LogLevel> Levels { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) => Levels.Add(logLevel);
    }
}
