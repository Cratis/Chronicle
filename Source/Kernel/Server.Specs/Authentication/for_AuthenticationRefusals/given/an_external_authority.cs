// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Cratis.Chronicle.Server.Authentication.for_AuthenticationRefusals.given;

public class an_external_authority : a_refused_grpc_call
{
    internal const string ExternalSubject = Subject;
    const string Issuer = "https://identity.example";

    static readonly SymmetricSecurityKey _key = new(RandomNumberGenerator.GetBytes(32));
    protected bool _chainedRan;

    void Establish() => SetUpAuthentication(internalAuthority: false, ConfigureBearer);

    protected virtual void ConfigureAuthority(JwtBearerOptions options) => UseLocalAuthority(options);

    internal static void UseLocalAuthority(JwtBearerOptions options)
    {
        options.Configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
        options.Configuration.SigningKeys.Add(_key);
    }

    protected static string CreateToken(TimeSpan timeUntilExpiration, bool validSignature = true) =>
        IssueToken(timeUntilExpiration, validSignature: validSignature);

    internal static string IssueToken(TimeSpan timeUntilExpiration, string? issuer = null, bool validSignature = true)
    {
        var now = DateTime.UtcNow;
        var key = validSignature ? _key : new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32));
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Audience = "chronicle",
            Issuer = issuer ?? Issuer,
            Expires = now.Add(timeUntilExpiration),
            IssuedAt = now.AddHours(-1),
            NotBefore = now.AddHours(-1),
            Claims = new Dictionary<string, object> { [JwtRegisteredClaimNames.Sub] = Subject },
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        });
    }

    void ConfigureBearer(IServiceCollection services) => services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
    {
        ConfigureAuthority(options);
        options.Events.OnChallenge = _ =>
        {
            _chainedRan = true;
            return Task.CompletedTask;
        };
    });
}
