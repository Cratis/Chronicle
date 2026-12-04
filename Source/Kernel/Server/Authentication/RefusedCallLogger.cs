// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Clients;
using Cratis.Chronicle.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.Net.Http.Headers;

namespace Cratis.Chronicle.Server.Authentication;

/// <summary>
/// Logs why a gRPC call was refused by authentication or the authorization policy, then lets the default handler respond as usual.
/// </summary>
internal sealed class RefusedCallLogger : IAuthorizationMiddlewareResultHandler
{
    const string AuthenticationScheme = "MultiScheme";
    readonly RefusalLogThrottle _throttle = new();
    readonly ILogger<RefusedCallLogger> _logger;
    readonly TimeProvider _timeProvider;
    readonly IAuthorizationMiddlewareResultHandler _inner;

    /// <summary>
    /// Initializes a new instance of the <see cref="RefusedCallLogger"/> class.
    /// </summary>
    /// <param name="logger">The <see cref="ILogger{T}"/>.</param>
    /// <param name="timeProvider">The <see cref="TimeProvider"/>.</param>
    public RefusedCallLogger(ILogger<RefusedCallLogger> logger, TimeProvider timeProvider)
        : this(logger, timeProvider, new AuthorizationMiddlewareResultHandler())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RefusedCallLogger"/> class with the handler that produces the response.
    /// </summary>
    /// <param name="logger">The <see cref="ILogger{T}"/>.</param>
    /// <param name="timeProvider">The <see cref="TimeProvider"/>.</param>
    /// <param name="inner">The handler that produces the response.</param>
    internal RefusedCallLogger(ILogger<RefusedCallLogger> logger, TimeProvider timeProvider, IAuthorizationMiddlewareResultHandler inner)
    {
        _logger = logger;
        _timeProvider = timeProvider;
        _inner = inner;
    }

    /// <inheritdoc/>
    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        try
        {
            if ((authorizeResult.Challenged || authorizeResult.Forbidden) && IsGrpc(context))
            {
                await Log(context, authorizeResult);
            }
        }
        catch (Exception ex)
        {
            // Logging why a call was refused must never change the response to it.
            _logger.FailedToLogRefusal(ex);
        }

        await _inner.HandleAsync(next, context, policy, authorizeResult);
    }

    static bool IsGrpc(HttpContext context) =>
        context.Request.ContentType?.StartsWith("application/grpc", StringComparison.OrdinalIgnoreCase) == true;

    static string? SchemeOf(HttpContext context)
    {
        var header = context.Request.Headers[HeaderNames.Authorization].ToString();
        if (string.IsNullOrWhiteSpace(header)) return null;
        var space = header.IndexOf(' ', StringComparison.Ordinal);
        return space < 0 ? header : header[..space];
    }

    async Task Log(HttpContext context, PolicyAuthorizationResult authorizeResult)
    {
        string outcome;
        string reason;
        var detail = string.Empty;
        var subject = "<unidentified>";
        if (authorizeResult.Challenged)
        {
            outcome = "unauthenticated";
            var result = await context.AuthenticateAsync(AuthenticationScheme);
            (reason, detail) = RefusedCallReasons.Classify(result, SchemeOf(context));
        }
        else
        {
            outcome = "permission_denied";
            reason = RefusedCallReasons.PolicyForbidden;
            var owner = ConnectionOwner.From(context.User);
            if (!owner.IsUnidentified) subject = owner.Subject;
        }

        var rpc = context.Request.Path.Value ?? string.Empty;
        if (_throttle.ShouldLog($"{rpc}|{outcome}|{reason}", _timeProvider.GetUtcNow(), out var suppressed))
        {
            _logger.CallRefused(rpc, outcome, reason, detail, subject, suppressed);
        }
    }
}
