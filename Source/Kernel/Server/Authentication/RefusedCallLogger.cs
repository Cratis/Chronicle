// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Clients;
using Cratis.Chronicle.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.Net.Http.Headers;

namespace Cratis.Chronicle.Server.Authentication;

/// <summary>
/// Logs why a gRPC call was refused by authentication or the authorization policy, then always lets the handler it decorates respond.
/// </summary>
/// <remarks>
/// It reads the reason recorded during validation (see <see cref="RefusedCallCapture"/>); it never authenticates again and never
/// logs an exception, a header, a token or a raw value from the request.
/// </remarks>
/// <param name="logger">The <see cref="ILogger{T}"/>.</param>
/// <param name="timeProvider">The <see cref="TimeProvider"/>.</param>
/// <param name="throttle">The <see cref="RefusalLogThrottle"/> shared by everything that logs refusals.</param>
/// <param name="inner">The handler that produces the response.</param>
internal sealed class RefusedCallLogger(
    ILogger<RefusedCallLogger> logger,
    TimeProvider timeProvider,
    RefusalLogThrottle throttle,
    IAuthorizationMiddlewareResultHandler inner) : IAuthorizationMiddlewareResultHandler
{
    /// <inheritdoc/>
    public Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        try
        {
            if ((authorizeResult.Challenged || authorizeResult.Forbidden) && IsGrpc(context))
            {
                Log(context, authorizeResult);
            }
        }
        catch (Exception ex)
        {
            // Logging why a call was refused must never change the response to it, or keep the handler from running.
            FailedToLog(ex);
        }

        return inner.HandleAsync(next, context, policy, authorizeResult);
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

    void Log(HttpContext context, PolicyAuthorizationResult authorizeResult)
    {
        string outcome;
        string reason;
        var detail = string.Empty;
        var subject = "<unidentified>";
        if (authorizeResult.Challenged)
        {
            outcome = "unauthenticated";
            (reason, detail) = RefusedCallCapture.Recorded(context) ?? RefusedCallReasons.Unrecorded(SchemeOf(context));
        }
        else
        {
            outcome = "permission_denied";
            reason = RefusedCallReasons.PolicyForbidden;
            var owner = ConnectionOwner.From(context.User);
            if (!owner.IsUnidentified) subject = RefusalFingerprint.Of(owner.Subject);
        }

        var rpc = RefusedCallReasons.RpcName(context.Request.Path.Value);
        if (throttle.ShouldLog($"{rpc}|{outcome}|{reason}|{detail}", timeProvider.GetUtcNow(), out var suppressed))
        {
            logger.CallRefused(rpc, outcome, reason, detail, subject, suppressed);
        }
    }

    void FailedToLog(Exception exception)
    {
        try
        {
            logger.FailedToLogRefusal(exception.GetType().Name);
        }
#pragma warning disable RCS1075 // Not even reporting the failure may keep the response from being sent.
        catch (Exception)
#pragma warning restore RCS1075
        {
        }
    }
}
