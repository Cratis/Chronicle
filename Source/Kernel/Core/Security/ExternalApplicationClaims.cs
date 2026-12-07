// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Security;

/// <summary>
/// Matches listed applications against the claims of validated external-authority identities.
/// </summary>
public static class ExternalApplicationClaims
{
    static readonly HashSet<string> _externalClientClaims = ["client_id", "azp"];

    /// <summary>
    /// Gets whether one external-authority identity carries both the application claim and a listed client id.
    /// </summary>
    /// <param name="principal">The principal to inspect.</param>
    /// <param name="applicationClaim">The configured application claim, if any.</param>
    /// <param name="clientIds">The listed client ids.</param>
    /// <returns>True when the identity carries both exact claims; otherwise false.</returns>
    public static bool IsApplication(ClaimsPrincipal principal, ExternalApplicationClaim? applicationClaim, IEnumerable<string> clientIds)
    {
        if (applicationClaim is null || !IsComplete(applicationClaim)) return false;

        return principal.Identities.Any(identity => ExternalAuthority.Validated(identity) &&
            MatchesApplication(identity, applicationClaim, clientIds));
    }

    static bool IsComplete(ExternalApplicationClaim claim) =>
        !string.IsNullOrWhiteSpace(claim.Type) && !string.IsNullOrWhiteSpace(claim.Value);

    static bool MatchesApplication(ClaimsIdentity identity, ExternalApplicationClaim claim, IEnumerable<string> clientIds) =>
        ExternalAuthority.HasClaim(identity, claim.Type, claim.Value) &&
        identity.Claims.Any(candidate => IsListedClient(candidate, clientIds));

    static bool IsListedClient(Claim claim, IEnumerable<string> clientIds) =>
        _externalClientClaims.Contains(claim.Type) && !string.IsNullOrEmpty(claim.Value) &&
        clientIds.Contains(claim.Value, StringComparer.Ordinal);
}
