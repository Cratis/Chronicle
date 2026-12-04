// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net.Sockets;
using Microsoft.AspNetCore.Authentication;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Validation.AspNetCore;

namespace Cratis.Chronicle.Server.Authentication;

/// <summary>
/// Classifies why a call was refused authentication into a stable reason. Only exception types and error codes are
/// used, never the token, the header or an exception message.
/// </summary>
#pragma warning disable SA1600 // The reasons are named by their values.
internal static class RefusedCallReasons
{
    internal const string TokenMissing = "token_missing";
    internal const string UnsupportedCredentials = "unsupported_credentials";
    internal const string TokenExpired = "token_expired";
    internal const string TokenNotYetValid = "token_not_yet_valid";
    internal const string TokenSignatureInvalid = "token_signature_invalid";
    internal const string TokenAudienceInvalid = "token_audience_invalid";
    internal const string TokenIssuerInvalid = "token_issuer_invalid";
    internal const string AuthorityUnreachable = "authority_unreachable";
    internal const string TokenInvalid = "token_invalid";
    internal const string TokenNoLongerValid = "token_no_longer_valid";
    internal const string TokenRejected = "token_rejected";
    internal const string ValidationError = "validation_error";
    internal const string PolicyForbidden = "policy_forbidden";

#pragma warning restore SA1600

    /// <summary>
    /// Classifies the failed authentication of a call.
    /// </summary>
    /// <param name="result">The <see cref="AuthenticateResult"/>.</param>
    /// <param name="authorizationScheme">The scheme of the Authorization header, or null when there is none.</param>
    /// <returns>The reason, and a detail that is an exception type or an error code.</returns>
    internal static (string Reason, string Detail) Classify(AuthenticateResult result, string? authorizationScheme)
    {
        if (authorizationScheme is null) return (TokenMissing, string.Empty);
        if (!authorizationScheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase)) return (UnsupportedCredentials, string.Empty);
        if (result.None) return (TokenMissing, string.Empty);

        if (result.Properties?.Items.TryGetValue(OpenIddictValidationAspNetCoreConstants.Properties.ErrorUri, out var errorUri) == true
            && ErrorIdOf(errorUri) is { } id)
        {
            return (id switch
            {
                "ID2019" => TokenNoLongerValid,
                "ID2004" => TokenInvalid,
                _ => TokenRejected
            }, id);
        }

        for (var exception = result.Failure; exception is not null; exception = exception.InnerException)
        {
            var reason = exception switch
            {
                SecurityTokenExpiredException => TokenExpired,
                SecurityTokenNotYetValidException => TokenNotYetValid,
                SecurityTokenInvalidSignatureException or SecurityTokenSignatureKeyNotFoundException => TokenSignatureInvalid,
                SecurityTokenInvalidAudienceException => TokenAudienceInvalid,
                SecurityTokenInvalidIssuerException => TokenIssuerInvalid,
                HttpRequestException or IOException or SocketException => AuthorityUnreachable,
                _ => null
            };
            if (reason is not null) return (reason, exception.GetType().FullName ?? string.Empty);
        }

        return result.Failure is SecurityTokenException
            ? (TokenInvalid, result.Failure.GetType().FullName ?? string.Empty)
            : (ValidationError, result.Failure?.GetType().FullName ?? string.Empty);
    }

    static string? ErrorIdOf(string? errorUri)
    {
        var id = errorUri?[(errorUri.LastIndexOf('/') + 1)..];
        return id is { Length: 6 } && id.StartsWith("ID", StringComparison.Ordinal) && id[2..].All(char.IsAsciiDigit) ? id : null;
    }
}
