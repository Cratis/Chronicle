// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Compliance;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Federation.for_FederationPeerEnrollment;

public class when_the_pending_key_is_for_a_different_operation : given.a_federation_authority
{
    [Fact]
    async Task should_wait_for_the_live_staging_without_contacting_the_authority()
    {
        const string slot = "pending-identity";
        var peerRegistry = new given.FakeCertificateRegistry();
        var staged = new FederationPendingKeyStaged("renewal", _time.GetUtcNow(), "another-staging", "simulated-wrapped-key");
        await peerRegistry.Append(slot, staged);
        using var kekFiles = new given.KeyEncryptionKeyFile();
        var protection = given.KeyEncryptionKeyFile.Protection(kekFiles.Create(), custody: Substitute.For<IEncryptionKeyStorage>());
        var logger = new given.CapturingLogger<FederationEnrolledIdentities>();
        using var identities = new FederationEnrolledIdentities(peerRegistry, protection, logger);
        var transport = new given.InProcessEnrollmentTransport(_authority, _keys.Authority);
        using var peer = new FederationPeerEnrollment(identities, transport, _time, NullLogger<FederationPeerEnrollment>.Instance);
        var code = (await _authority.CreateEnrollment("acme", "prod")).Code;

        var refusal = await Catch.Exception(() => peer.Redeem(code));

        refusal.ShouldBeOfExactType<InvalidFederationEnrollment>();
        transport.Fetches.ShouldEqual(1); // The authority is verified first; only the certificate request is withheld.
        transport.Redemptions.ShouldEqual(0);
        (await peerRegistry.GetPendingKey()).ShouldEqual(staged);
        peerRegistry.Appended.Count.ShouldEqual(1);
        logger.Entries.Count.ShouldEqual(1);
        logger.Contains(staged.ProtectedPrivateKey).ShouldBeFalse();

        await peerRegistry.Append(slot, new FederationPendingKeyCleared(staged.StagingId));
        var redeemed = await peer.Redeem(code);

        (await peerRegistry.GetInstalledIdentity())!.Serial.ShouldEqual(redeemed.Serial);
    }
}
