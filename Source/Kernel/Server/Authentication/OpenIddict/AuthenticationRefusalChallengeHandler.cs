// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.AspNetCore;
using OpenIddict.Abstractions;
using OpenIddict.Validation;

namespace Cratis.Chronicle.Server.Authentication.OpenIddict;

/// <summary>
/// Records the refusal already attached to an OpenIddict validation challenge.
/// </summary>
/// <param name="refusals">The authentication refusal diagnostic.</param>
internal sealed class AuthenticationRefusalChallengeHandler(AuthenticationRefusals refusals)
    : IOpenIddictValidationHandler<OpenIddictValidationEvents.ProcessChallengeContext>
{
    /// <summary>
    /// Gets the handler descriptor, ordered after OpenIddict attaches challenge errors and parameters.
    /// </summary>
    internal static OpenIddictValidationHandlerDescriptor Descriptor { get; } = OpenIddictValidationHandlerDescriptor
        .CreateBuilder<OpenIddictValidationEvents.ProcessChallengeContext>()
        .UseSingletonHandler<AuthenticationRefusalChallengeHandler>()
        .SetOrder(OpenIddictValidationHandlers.AttachCustomChallengeParameters.Descriptor.Order + 1_000)
        .SetType(OpenIddictValidationHandlerType.Custom)
        .Build();

    /// <inheritdoc/>
    public ValueTask HandleAsync(OpenIddictValidationEvents.ProcessChallengeContext context)
    {
        if (context.Transaction.GetHttpRequest()?.HttpContext is { } http)
        {
            var detail = ErrorId(context.Response.ErrorUri);

            // ID2019 also means an invalidated token entry when entry validation is enabled. Split those cases
            // if Chronicle starts validating token entries instead of relying on self-contained access tokens.
            var reason = (context.Response.Error, detail) switch
            {
                (OpenIddictConstants.Errors.MissingToken, _) => AuthenticationRefusalReason.TokenMissing,
                (_, "ID2019") => AuthenticationRefusalReason.TokenExpired,
                (_, "ID2170") => AuthenticationRefusalReason.AuthorityUnreachable,
                (OpenIddictConstants.Errors.InvalidToken, _) => AuthenticationRefusalReason.TokenInvalid,
                _ => AuthenticationRefusalReason.Unclassified
            };
            refusals.Record(http, reason, detail);
        }

        return ValueTask.CompletedTask;
    }

    static string ErrorId(string? errorUri)
    {
        if (errorUri is null)
        {
            return "none";
        }

        var id = errorUri.AsSpan(errorUri.LastIndexOf('/') + 1);
        return id is ['I', 'D', >= '0' and <= '9', >= '0' and <= '9', >= '0' and <= '9', >= '0' and <= '9']
            ? id.ToString()
            : "none";
    }
}
