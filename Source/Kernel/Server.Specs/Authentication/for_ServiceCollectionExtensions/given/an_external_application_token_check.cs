// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using System.Text;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Cratis.Chronicle.Server.Authentication.for_ServiceCollectionExtensions.given;

public class an_external_application_token_check : chronicle_authentication_services
{
    protected AuthorizationOutcome _outcome;

    protected async Task<AuthorizationOutcome> Decide(Dictionary<string, object> claims)
    {
        const string authority = "https://identity.example";
        var authenticationServices = BuildServicesWithExternalAdministratorClaim(new ExternalAdministratorClaim { Type = "roles", Value = "chronicle-admin" });
        await using var provider = authenticationServices.ServiceProvider;

        var jwtOptions = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(JwtBearerDefaults.AuthenticationScheme);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("spec-only-signing-key-0123456789-abcdef"));
        var parameters = jwtOptions.TokenValidationParameters.Clone();
        parameters.IssuerSigningKey = key;
        parameters.ValidIssuer = authority;

        var handler = new JsonWebTokenHandler { MapInboundClaims = jwtOptions.MapInboundClaims };
        var token = handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = authority,
            Audience = "chronicle",
            Claims = claims,
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        });
        var validation = await handler.ValidateTokenAsync(token, parameters);
        validation.IsValid.ShouldBeTrue();

        var options = Options.Create(new ChronicleOptions
        {
            Authentication = new() { Authority = authority, ExternalApplicationClaim = new() { Type = "idtyp", Value = "app" } },
            Federation = new() { Hosted = new() { Applications = ["operator-app"] } }
        });
        var principal = new ClaimsPrincipal(validation.ClaimsIdentity);
        var decisions = new AuthorizationDecisions(options, NullLogger<AuthorizationDecisions>.Instance);
        var decision = await decisions.Decide(principal, WellKnownCapabilities.ManageFederation, AuthorizationScope.Kernel);
        return decision.Outcome;
    }
}
