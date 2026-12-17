// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Chronicle.Storage.EventTypes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Federation.for_FederationCertificateRegistry;

public class when_the_log_owner_does_not_recognize_a_pending_event : given.a_federation_registry
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_allow_local_enrollment_without_logging_key_material(bool throws)
    {
        var logger = new given.CapturingLogger<FederationCertificateRegistry>();
        string? wrapped = null;
        _pendingAppend = (type, content) =>
        {
            wrapped = content[nameof(FederationPendingKeyStaged.ProtectedPrivateKey)]!.GetValue<string>();
            var failure = new UnknownEventType(EventStoreName.System, type.Id);
            if (throws)
            {
                throw failure;
            }

            return AppendResult.Failed(CorrelationId.New(), new AppendError[] { failure.Message });
        };
        var keys = new given.FakeAuthorityKeys();
        var time = new given.ControllableTimeProvider();
        _options = new()
        {
            Federation = new()
            {
                Enabled = true,
                Hosted = new()
                {
                    Enabled = true,
                    PublicEndpoint = "https://federation.example.com:35100",
                    TrustDomain = "example"
                }
            }
        };
        var authority = new FederationAuthority(new given.FakeCertificateRegistry(), keys, Options.Create(_options), time, NullLogger<FederationAuthority>.Instance);
        var code = (await authority.CreateEnrollment("acme", "prod")).Code;
        var transport = new given.InProcessEnrollmentTransport(authority, keys.Authority);
        using var registry = CreateCertificateRegistry(logger);
        using var kekFiles = new given.KeyEncryptionKeyFile();
        using var identities = new FederationEnrolledIdentities(registry, given.KeyEncryptionKeyFile.Protection(kekFiles.Create(), custody: Substitute.For<IEncryptionKeyStorage>()));
        using var peer = new FederationPeerEnrollment(identities, transport, time, NullLogger<FederationPeerEnrollment>.Instance);

        var redeemed = await peer.Redeem(code);

        using var restarted = CreateCertificateRegistry();
        (await restarted.GetInstalledIdentity())!.Serial.ShouldEqual(redeemed.Serial);
        (await registry.GetPendingKey()).ShouldBeNull();
        _appended.Exists(_ => _.Content is FederationPendingKeyStaged).ShouldBeFalse();
        logger.Entries.Count.ShouldEqual(1);
        logger.Contains(wrapped!).ShouldBeFalse();
        logger.Contains(nameof(FederationPendingKeyStaged.ProtectedPrivateKey)).ShouldBeFalse();
    }
}
