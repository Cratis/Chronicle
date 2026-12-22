// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Server.for_KernelHostedServices.given;

public class mapped_grpc_services_with_enforced_entitlements : an_unstarted_kernel_application
{
    const string AdministratorClaimType = "roles";
    const string AdministratorClaimValue = "chronicle-admin";

    protected override bool EnforceStoreEntitlements => true;

    protected override ExternalAdministratorClaim AdministratorClaim => new()
    {
        Type = AdministratorClaimType,
        Value = AdministratorClaimValue
    };

    protected override void ConfigureServices() => _services.AddSingleton(Substitute.For<IAdministratorPrivileges>());

    protected static Task EnsureSystemRead() => SystemStoreGuard.Ensure(default, new("System", "first"), StoreAccess.Read);

    protected async Task<Exception?> TryReadSystemAs(bool isAdministrator)
    {
        var identity = new ClaimsIdentity([new Claim("sub", "caller")], ExternalAuthority.AuthenticationType);
        if (isAdministrator) identity.AddClaim(new Claim(AdministratorClaimType, AdministratorClaimValue));
        await using var scope = _app.Services.CreateAsyncScope();
        var accessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
        var previous = accessor.HttpContext;
        accessor.HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(identity),
            RequestServices = scope.ServiceProvider
        };
        try
        {
            return await Catch.Exception(EnsureSystemRead);
        }
        finally
        {
            accessor.HttpContext = previous;
        }
    }

    void Establish() => _app.MapGrpcServices();
}
