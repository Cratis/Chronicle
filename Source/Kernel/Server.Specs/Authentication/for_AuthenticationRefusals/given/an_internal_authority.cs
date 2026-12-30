// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using OpenIddict.Server.DataProtection;

namespace Cratis.Chronicle.Server.Authentication.for_AuthenticationRefusals.given;

public class an_internal_authority : a_refused_grpc_call
{
    void Establish() => SetUpAuthentication(internalAuthority: true);

    protected Task<string> CreateToken(string audience, TimeSpan timeUntilExpiration) =>
        IssueToken(_authentication.ServiceProvider, Subject, audience, timeUntilExpiration);

    internal static async Task<string> IssueToken(IServiceProvider services, string subject, string audience, TimeSpan timeUntilExpiration)
    {
        var now = DateTimeOffset.UtcNow;
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(OpenIddictConstants.Claims.Subject, subject)], "Test"));
        principal.SetCreationDate(now.AddHours(-1));
        principal.SetExpirationDate(now.Add(timeUntilExpiration));
        principal.SetClaim(OpenIddictConstants.Claims.Private.Issuer, "https://localhost:35000/");
        principal.SetTokenType(OpenIddictConstants.TokenTypeIdentifiers.AccessToken);
        principal.SetAudiences(audience);

        await using var scope = services.CreateAsyncScope();
        var transaction = await scope.ServiceProvider.GetRequiredService<IOpenIddictServerFactory>().CreateTransactionAsync();
        var context = new OpenIddictServerEvents.GenerateTokenContext(transaction)
        {
            Principal = principal,
            TokenType = OpenIddictConstants.TokenTypeIdentifiers.AccessToken
        };
        await scope.ServiceProvider.GetRequiredService<OpenIddictServerDataProtectionHandlers.Protection.GenerateDataProtectionToken>().HandleAsync(context);
        return context.Token!;
    }
}
