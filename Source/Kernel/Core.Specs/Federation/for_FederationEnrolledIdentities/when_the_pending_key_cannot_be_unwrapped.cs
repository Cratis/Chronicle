// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Federation.for_FederationEnrolledIdentities;

public class when_the_pending_key_cannot_be_unwrapped : given.a_federation_authority
{
    readonly given.CapturingLogger<FederationEnrolledIdentities> _logger = new();
    readonly given.FakeCertificateRegistry _peerRegistry = new();
    FederationPendingKeyStaged _staged;
    Exception _refusal;
    int _issuedCertificates;
    FederationPendingKeyStaged? _pending;
    FederationIdentityInstalled? _installed;

    async Task Because()
    {
        _staged = new("enrollment", _time.GetUtcNow(), "shared-staging", "c2ltdWxhdGVkLXdyYXBwZWQta2V5");
        await _peerRegistry.Append("pending-identity", _staged);
        var protection = Substitute.For<IFederationKeyProtection>();
        protection.Unprotect(Arg.Any<byte[]>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(Task.FromException<byte[]>(new CryptographicException($"Cannot unwrap {_staged.ProtectedPrivateKey}")));
        using var identities = new FederationEnrolledIdentities(_peerRegistry, protection, _logger);
        var transport = new given.InProcessEnrollmentTransport(_authority, _keys.Authority);
        using var peer = new FederationPeerEnrollment(identities, transport, _time, NullLogger<FederationPeerEnrollment>.Instance);
        var code = (await _authority.CreateEnrollment("acme", "prod")).Code;

        _refusal = await Catch.Exception(() => peer.Redeem(code));

        _issuedCertificates = (await _registry.GetIssuedCertificates()).Count;
        _pending = await _peerRegistry.GetPendingKey();
        _installed = await _peerRegistry.GetInstalledIdentity();
    }

    [Fact] void should_attempt_enrollment_with_a_usable_key() => _issuedCertificates.ShouldEqual(1);
    [Fact] void should_leave_the_shared_slot_untouched() => _pending.ShouldEqual(_staged);
    [Fact] void should_not_stage_the_attempt_key() => _peerRegistry.Appended.Count.ShouldEqual(1);
    [Fact] void should_not_install_using_an_unstaged_key() => _installed.ShouldBeNull();
    [Fact] void should_not_report_a_successful_install() => _refusal.ShouldBeOfExactType<InvalidFederationEnrollment>();
    [Fact] void should_log_the_unwrap_failure_without_key_material()
    {
        _logger.Entries.Count.ShouldEqual(1);
        _logger.Contains(_staged.ProtectedPrivateKey).ShouldBeFalse();
    }
}
