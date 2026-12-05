// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server.Authentication;

/// <summary>
/// Provides the stable log codes for authentication refusals.
/// </summary>
internal static class AuthenticationRefusalReasonExtensions
{
    /// <summary>
    /// Gets the stable log code for a refusal reason.
    /// </summary>
    /// <param name="reason">The reason authentication refused the call.</param>
    /// <returns>The log code.</returns>
    internal static string ToLogValue(this AuthenticationRefusalReason reason) => reason switch
    {
        AuthenticationRefusalReason.TokenMissing => "token_missing",
        AuthenticationRefusalReason.TokenExpired => "token_expired",
        AuthenticationRefusalReason.TokenInvalid => "token_invalid",
        AuthenticationRefusalReason.AuthorityUnreachable => "authority_unreachable",
        _ => "unclassified"
    };
}
