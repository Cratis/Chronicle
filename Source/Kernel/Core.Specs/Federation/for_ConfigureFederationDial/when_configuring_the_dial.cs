// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Cratis.Arc.Authorization;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Federation.for_ConfigureFederationDial;

public class when_configuring_the_dial : Specification
{
    static readonly ConfigureFederationDial _command = new("customer", "prod", "Direct", true, []);

    [Theory]
    [InlineData(true, true, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, true)]
    async Task should_restrict_only_callers_that_are_not_administrators(bool administrator, bool enrolled, bool restricted)
    {
        var registry = Substitute.For<IFederationRegistry>();
        await _command.Handle(registry, Identities(enrolled), Principal(), Administrator(administrator));

        await registry.Received(1).ConfigureDial(Arg.Any<FederationDialOptions>(), restricted);
    }

    [Fact]
    async Task should_refuse_an_application_before_the_kernel_is_enrolled()
    {
        var registry = Substitute.For<IFederationRegistry>();

        var failure = await Catch.Exception(() => _command.Handle(registry, Identities(false), Principal(), Administrator(false)));

        failure.ShouldBeOfExactType<InvalidFederationBinding>();
        await registry.DidNotReceiveWithAnyArgs().ConfigureDial(default!, default);
    }

    static IFederationEnrolledIdentities Identities(bool enrolled)
    {
        var identities = Substitute.For<IFederationEnrolledIdentities>();
        if (enrolled)
        {
            using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var request = new CertificateRequest("CN=Test federation peer", key, HashAlgorithmName.SHA256);
            var now = DateTimeOffset.UtcNow;
            var certificate = request.CreateSelfSigned(now.AddDays(-1), now.AddDays(1));
            identities.Get().Returns(new FederationEnrolledIdentity(certificate, certificate, "peer", "serial", now.AddDays(-1), now.AddDays(1), "https://peer", ""));
        }

        return identities;
    }

    static ICurrentPrincipalAccessor Principal()
    {
        var accessor = Substitute.For<ICurrentPrincipalAccessor>();
        accessor.Current.Returns(new ClaimsPrincipal(new ClaimsIdentity("test")));
        return accessor;
    }

    static IAdministratorAuthorization Administrator(bool administrator)
    {
        var authorization = Substitute.For<IAdministratorAuthorization>();
        authorization.IsAuthorized(Arg.Any<ClaimsPrincipal>()).Returns(administrator);
        return authorization;
    }
}
