// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using Cratis.Chronicle.Storage.Compliance;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Federation.for_FederationEnrolledIdentities;

public class when_the_pending_key_cannot_be_unwrapped : given.a_federation_authority
{
    [Fact]
    async Task should_refuse_without_contacting_the_authority_and_allow_a_readable_silo_to_retry()
    {
        var peerRegistry = new given.FakeCertificateRegistry();
        using var kekFiles = new given.KeyEncryptionKeyFile();
        var protection = given.KeyEncryptionKeyFile.Protection(kekFiles.Create(), custody: Substitute.For<IEncryptionKeyStorage>());
        using var readable = new FederationEnrolledIdentities(peerRegistry, protection);
        var now = _time.GetUtcNow();
        (await readable.StagePendingKey("enrollment", now, now, null))!.Value.Key.Dispose();
        var staged = (await peerRegistry.GetPendingKey())!;
        var unreadable = Substitute.For<IFederationKeyProtection>();
        unreadable.Unprotect(Arg.Any<byte[]>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(Task.FromException<byte[]>(new CryptographicException($"Cannot unwrap {staged.ProtectedPrivateKey}")));
        var logger = new given.CapturingLogger<FederationEnrolledIdentities>();
        using var identities = new FederationEnrolledIdentities(peerRegistry, unreadable, logger);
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

        using var retry = new FederationPeerEnrollment(readable, transport, _time, NullLogger<FederationPeerEnrollment>.Instance);
        var redeemed = await retry.Redeem(code);

        transport.Redemptions.ShouldEqual(1);
        (await peerRegistry.GetInstalledIdentity())!.Serial.ShouldEqual(redeemed.Serial);
    }
}
