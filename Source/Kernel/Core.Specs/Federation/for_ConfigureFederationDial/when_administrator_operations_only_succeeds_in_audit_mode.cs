// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Cratis.Arc.Authorization;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Federation.for_ConfigureFederationDial;

public class when_administrator_operations_only_succeeds_in_audit_mode : given.a_federation_registry
{
    readonly ConfigureFederationDial _move = new("other", "prod", "Direct", true, []);
    readonly ClaimsPrincipal _caller = new(new ClaimsIdentity([new Claim("name", "enrollment-app")], "spec"));
    ServiceProvider _services;
    X509Certificate2 _certificate;
    ICurrentPrincipalAccessor _principal;
    IFederationEnrolledIdentities _identities;
    bool _operationsAllowed;
    bool _administratorAllowed;
    bool _enrollmentAllowed;
    Exception? _failure;

    async Task Establish()
    {
        await _registry.ConfigureDial(new() { Enabled = true, EventStore = "customer", Namespace = "prod", LogicalSource = "Direct" }, true);

        _services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(Options.Create(new ChronicleOptions
            {
                Federation = new() { Enrollment = new() { Applications = ["enrollment-app"] } }
            }))
            .AddSingleton(Substitute.For<IAdministratorPrivileges>())
            .AddChronicleAdministratorAuthorization()
            .BuildServiceProvider();
        var authorization = _services.GetRequiredService<IAuthorizationService>();

        // Use a kernel-scoped resource: ordinary stores aren't subject to the operational policy.
        var resource = new DefaultHttpContext { User = _caller, RequestServices = _services };
        _operationsAllowed = (await authorization.AuthorizeAsync(_caller, resource, WellKnownAuthorizationPolicies.AdministratorOperations)).Succeeded;
        _administratorAllowed = (await authorization.AuthorizeAsync(_caller, resource, WellKnownAuthorizationPolicies.Administrator)).Succeeded;
        _enrollmentAllowed = (await authorization.AuthorizeAsync(_caller, resource, WellKnownAuthorizationPolicies.FederationEnrollment)).Succeeded;

        _principal = Substitute.For<ICurrentPrincipalAccessor>();
        _principal.Current.Returns(_caller);
        _identities = Substitute.For<IFederationEnrolledIdentities>();
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=Test federation peer", key, HashAlgorithmName.SHA256);
        var now = DateTimeOffset.UtcNow;
        _certificate = request.CreateSelfSigned(now.AddDays(-1), now.AddDays(1));
        _identities.Get().Returns(new FederationEnrolledIdentity(_certificate, _certificate, "peer", "serial", now.AddDays(-1), now.AddDays(1), "https://peer", ""));
    }

    async Task Because() => _failure = await Catch.Exception(() =>
        _move.Handle(_registry, _identities, _principal, _services.GetRequiredService<IAdministratorAuthorization>()));

    [Fact] void should_pass_the_administrator_operations_policy_without_administrator_privilege() => (_operationsAllowed, _administratorAllowed).ShouldEqual((true, false));
    [Fact] void should_have_enrollment_access() => _enrollmentAllowed.ShouldBeTrue();
    [Fact] void should_refuse_to_move_the_binding() => _failure.ShouldBeOfExactType<InvalidFederationBinding>();
    [Fact] void should_not_record_a_move() => _appended.Count.ShouldEqual(1);

    void Destroy()
    {
        _services.Dispose();
        _certificate.Dispose();
    }
}
