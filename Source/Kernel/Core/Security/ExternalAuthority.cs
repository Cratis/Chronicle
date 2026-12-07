// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;

namespace Cratis.Chronicle.Security;

/// <summary>
/// Identifies principals validated against the configured external authority.
/// </summary>
public static class ExternalAuthority
{
    /// <summary>
    /// The authentication type set on identities produced by validating an external-authority token.
    /// </summary>
    public const string AuthenticationType = "Chronicle.ExternalAuthority";

    /// <summary>
    /// The claim property holding the original JWT claim name; the default of "JsonWebTokenHandler.ShortClaimTypeProperty".
    /// </summary>
    public const string ShortClaimTypeProperty = "http://schemas.xmlsoap.org/ws/2005/05/identity/claimproperties/ShortTypeName";

    /// <summary>
    /// Gets whether the identity was validated against the configured external authority.
    /// </summary>
    /// <param name="identity">The identity to inspect.</param>
    /// <returns>True when the identity is authenticated with the external authority's authentication type.</returns>
    public static bool Validated(ClaimsIdentity identity) =>
        identity.IsAuthenticated && string.Equals(identity.AuthenticationType, AuthenticationType, StringComparison.Ordinal);

    /// <summary>
    /// Gets whether the identity carries the configured claim, using either its mapped type or its original JWT name.
    /// </summary>
    /// <param name="identity">The identity to inspect.</param>
    /// <param name="type">The exact claim type.</param>
    /// <param name="value">The exact claim value.</param>
    /// <returns>True when a claim matches both the type and value ordinally.</returns>
    public static bool HasClaim(ClaimsIdentity identity, string? type, string? value)
    {
        foreach (var claim in identity.Claims)
        {
            if (string.Equals(claim.Value, value, StringComparison.Ordinal) && HasType(claim, type)) return true;
        }

        return false;
    }

    static bool HasType(Claim claim, string? type) =>
        string.Equals(claim.Type, type, StringComparison.Ordinal) ||
        (claim.Properties.TryGetValue(ShortClaimTypeProperty, out var shortType) && string.Equals(shortType, type, StringComparison.Ordinal));
}
