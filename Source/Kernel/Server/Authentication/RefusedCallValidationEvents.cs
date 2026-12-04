// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using OpenIddict.Abstractions;
using OpenIddict.Validation;

namespace Cratis.Chronicle.Server.Authentication;

/// <summary>
/// Records, during token validation, why a token is refused, so that the refusal can be logged without validating it again.
/// The validation itself, and the response to the caller, are untouched.
/// </summary>
internal static class RefusedCallValidationEvents
{
    /// <summary>
    /// Records the failure of the JWT bearer validation.
    /// </summary>
    /// <param name="context">The <see cref="AuthenticationFailedContext"/>.</param>
    /// <returns>A completed task.</returns>
    internal static Task RecordFailedJwt(AuthenticationFailedContext context)
    {
        var (reason, detail) = RefusedCallReasons.Classify(context.Exception);
        RefusedCallCapture.Record(context.HttpContext, reason, detail);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Records that the token OpenIddict is about to validate has expired. It runs just before OpenIddict's own expiry check,
    /// because OpenIddict reports an expired token and a revoked one with the same error.
    /// </summary>
    /// <param name="context">The <see cref="OpenIddictValidationEvents.ValidateTokenContext"/>.</param>
    /// <returns>A completed task.</returns>
    internal static ValueTask RecordExpiredToken(OpenIddictValidationEvents.ValidateTokenContext context)
    {
        if (HasExpired(context) && context.Transaction.GetHttpRequest()?.HttpContext is { } http)
        {
            RefusedCallCapture.Record(http, RefusedCallReasons.TokenExpired, "expiration_date");
        }

        return ValueTask.CompletedTask;
    }

    static bool HasExpired(OpenIddictValidationEvents.ValidateTokenContext context) =>
        context.Principal?.GetExpirationDate() is { } expiration && expiration <= TimeProvider.System.GetUtcNow();
}
