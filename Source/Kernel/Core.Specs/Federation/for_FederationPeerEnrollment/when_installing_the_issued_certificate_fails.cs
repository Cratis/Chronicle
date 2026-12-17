// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Compliance;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Federation.for_FederationPeerEnrollment;

public class when_installing_the_issued_certificate_fails : given.a_federation_authority
{
    [Fact]
    async Task should_keep_the_pending_key_for_the_retry()
    {
        var registry = new given.FakeCertificateRegistry
        {
            FailAppend = @event => @event is FederationIdentityInstalled ? new TimeoutException() : null
        };
        using var kekFiles = new given.KeyEncryptionKeyFile();
        using var identities = new FederationEnrolledIdentities(registry, given.KeyEncryptionKeyFile.Protection(kekFiles.Create(), custody: Substitute.For<IEncryptionKeyStorage>()));
        using var peer = new FederationPeerEnrollment(identities, new given.InProcessEnrollmentTransport(_authority, _keys.Authority), _time, NullLogger<FederationPeerEnrollment>.Instance);
        var code = (await _authority.CreateEnrollment("acme", "prod")).Code;

        var failure = await Catch.Exception(() => peer.Redeem(code));

        failure.ShouldBeOfExactType<TimeoutException>();
        (await registry.GetPendingKey()).ShouldNotBeNull();
        (await identities.Get()).ShouldBeNull();
    }
}
