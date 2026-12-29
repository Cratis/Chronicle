// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Server.Authentication;

/// <summary>
/// Determines whether a request uses the Identity bearer handler under its effective authorization policy.
/// </summary>
internal static class IdentityBearerTicket
{
    const string BearerPrefix = "Bearer ";

    /// <summary>
    /// Determines whether the policy admits Identity bearer tickets and the credential is one.
    /// </summary>
    /// <param name="context">The request context.</param>
    /// <param name="authorization">The authorization header.</param>
    /// <param name="policyScheme">The authentication policy scheme.</param>
    /// <returns>Whether the Identity bearer handler should validate the credential.</returns>
    internal static bool Applies(HttpContext context, string authorization, string policyScheme)
    {
        // Match the Identity handler's header parsing. A JWT is not an Identity ticket.
        if (!authorization.StartsWith(BearerPrefix, StringComparison.Ordinal) || authorization.AsSpan(BearerPrefix.Length).Contains('.'))
        {
            return false;
        }

        try
        {
            if (!PolicyNamesScheme(context, policyScheme))
            {
                return false;
            }

            var options = context.RequestServices.GetRequiredService<IOptionsMonitor<BearerTokenOptions>>().Get(IdentityConstants.BearerScheme);
            return options.BearerTokenProtector.Unprotect(authorization[BearerPrefix.Length..]) is not null;
        }
        catch (Exception)
        {
            // Let the normal bearer handler validate and report the refusal.
            return false;
        }
    }

    static bool PolicyNamesScheme(HttpContext context, string scheme)
    {
        var metadata = context.GetEndpoint()?.Metadata;
        var provider = context.RequestServices.GetRequiredService<IAuthorizationPolicyProvider>();
        var policy = AuthorizationPolicy.CombineAsync(
            provider,
            metadata?.GetOrderedMetadata<IAuthorizeData>() ?? [],
            metadata?.GetOrderedMetadata<AuthorizationPolicy>() ?? []);

        // CombineAsync also supplies the fallback when no policy metadata applies. Never wait here.
        return policy.IsCompletedSuccessfully && policy.Result?.AuthenticationSchemes.Contains(scheme, StringComparer.Ordinal) is true;
    }
}
