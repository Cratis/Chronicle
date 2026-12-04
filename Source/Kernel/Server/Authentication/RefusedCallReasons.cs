// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net.Sockets;
using Microsoft.IdentityModel.Tokens;

namespace Cratis.Chronicle.Server.Authentication;

/// <summary>
/// The stable reasons a call is refused authentication, and how they are told. Only exception types are used, never
/// the token, a header or an exception message.
/// </summary>
internal static class RefusedCallReasons
{
#pragma warning disable SA1600 // The reasons are named by their values.
    internal const string TokenMissing = "token_missing";
    internal const string UnsupportedCredentials = "unsupported_credentials";
    internal const string TokenExpired = "token_expired";
    internal const string TokenNotYetValid = "token_not_yet_valid";
    internal const string TokenSignatureInvalid = "token_signature_invalid";
    internal const string TokenAudienceInvalid = "token_audience_invalid";
    internal const string TokenIssuerInvalid = "token_issuer_invalid";
    internal const string AuthorityUnreachable = "authority_unreachable";
    internal const string TokenInvalid = "token_invalid";
    internal const string TokenRejected = "token_rejected";
    internal const string PolicyForbidden = "policy_forbidden";
#pragma warning restore SA1600

    /// <summary>
    /// The rpc name logged when the request path is not a gRPC method name.
    /// </summary>
    internal const string UnknownRpc = "unknown";

    /// <summary>
    /// Classifies a failed token validation by the type of the exception.
    /// </summary>
    /// <param name="failure">The <see cref="Exception"/> the validation failed with.</param>
    /// <returns>The reason, and the type of the exception that decided it.</returns>
    internal static (string Reason, string Detail) Classify(Exception failure)
    {
        for (var exception = (Exception?)failure; exception is not null; exception = exception.InnerException)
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
            if (reason is not null) return (reason, exception.GetType().Name);
        }

        return (failure is SecurityTokenException ? TokenInvalid : TokenRejected, failure.GetType().Name);
    }

    /// <summary>
    /// Tells why a call was refused when no validation step recorded a reason.
    /// </summary>
    /// <param name="authorizationScheme">The scheme of the Authorization header, or null when there is none.</param>
    /// <returns>The reason, and a detail.</returns>
    internal static (string Reason, string Detail) Unrecorded(string? authorizationScheme)
    {
        if (authorizationScheme is null) return (TokenMissing, string.Empty);
        if (!authorizationScheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase)) return (UnsupportedCredentials, string.Empty);

        // The token was presented and refused by a step that records no reason. The authority is OpenIddict, which reports
        // an expired token and a revoked or unknown one with the same error, so this is deliberately neutral.
        return (TokenRejected, "unrecorded");
    }

    /// <summary>
    /// Gets the canonical gRPC method name of a request path.
    /// </summary>
    /// <param name="path">The request path, such as /Cratis.Chronicle.Contracts.Clients.ConnectionService/Connect.</param>
    /// <returns>The service and method, such as ConnectionService/Connect, or <see cref="UnknownRpc"/> when the path is not one. The raw path is never returned.</returns>
    internal static string RpcName(string? path)
    {
        var segments = path?.Split('/');
        if (!IsMethodPath(segments))
        {
            return UnknownRpc;
        }

        return $"{segments![1][(segments[1].LastIndexOf('.') + 1)..]}/{segments[2]}";
    }

    static bool IsMethodPath(string[]? segments) =>
        segments is { Length: 3 } && segments[0].Length == 0 && IsName(segments[1]) && IsName(segments[2]) && !segments[2].Contains('.', StringComparison.Ordinal);

    static bool IsName(string value) => value.Length is > 0 and <= 128 && value.All(_ => char.IsAsciiLetterOrDigit(_) || _ is '.' or '_');
}
