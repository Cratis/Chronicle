// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Federation.given;

/// <summary>
/// A kernel that enrolled under one key-encryption key and was started again with another, so it cannot unwrap the identity it installed.
/// </summary>
public class a_peer_with_an_unreadable_identity : a_federation_authority
{
    protected FakeCertificateRegistry _peerRegistry;
    protected KeyEncryptionKeyFile _keyFiles;
    protected InProcessEnrollmentTransport _transport;
    protected string _usedCode;
    protected FederationIdentityInstalled _unreadable;
    protected string _lostKeyPath;
    protected FederationEnrolledIdentities _underTheLostKey;
    protected FederationEnrolledIdentities _identities;
    protected CapturingLogger<FederationPeerEnrollment> _logger;
    protected FederationPeerEnrollment _peer;

    async Task Establish()
    {
        _peerRegistry = new();
        _keyFiles = new();
        _usedCode = await NewCode();

        _lostKeyPath = _keyFiles.Create();
        _underTheLostKey = new(_peerRegistry, KeyEncryptionKeyFile.Protection(_lostKeyPath));
        using var enrolling = new FederationPeerEnrollment(_underTheLostKey, new InProcessEnrollmentTransport(_authority, _keys.Authority), _time, NullLogger<FederationPeerEnrollment>.Instance);
        await enrolling.Redeem(_usedCode);
        _unreadable = (await _peerRegistry.GetInstalledIdentity())!;

        // The counts of this one start after the enrollment above.
        _transport = new(_authority, _keys.Authority);
        _identities = new(_peerRegistry, KeyEncryptionKeyFile.Protection(_keyFiles.Create()));
        _logger = new();
        _peer = new(_identities, _transport, _time, _logger);
    }

    void Destroy()
    {
        _peer.Dispose();
        _identities.Dispose();
        _underTheLostKey.Dispose();
        _keyFiles.Dispose();
    }

    protected async Task<string> NewCode() => (await _authority.CreateEnrollment("acme", "prod")).Code;
}
