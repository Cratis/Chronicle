// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography.X509Certificates;

namespace Cratis.Chronicle.Federation.for_FederationAuthority;

public class when_revoking_a_predecessor_fails : given.a_federation_authority
{
    FederationIssuance _fromTheOldest;
    X509Certificate2 _oldest;
    X509Certificate2 _middle;
    bool _failed;

    async Task Because()
    {
        var code = await Enroll("acme", "prod");
        var (original, originalKey) = await Redeem(code);
        originalKey.Dispose();
        _oldest = CertificateOf(original);

        _time.Advance(TimeSpan.FromDays(8));
        using var firstKey = NewKey();
        var first = await _authority.Renew(_oldest.RawData, Csr(firstKey));
        _middle = CertificateOf(first);

        // The middle certificate is renewed, but revoking the oldest is not recorded, so the oldest stays live.
        _registry.FailAppend = @event => @event is FederationCertificateRevoked ? new FederationEventAppendFailed("x", "down") : null;
        using var secondKey = NewKey();
        try
        {
            await _authority.Renew(_middle.RawData, Csr(secondKey));
        }
        catch (FederationEventAppendFailed)
        {
            _failed = true;
        }

        _registry.FailAppend = null;

        // The middle certificate is revoked later, which leaves only a descendant of a descendant of the oldest.
        var identity = (await _registry.FindIssuedCertificate(_middle.SerialNumber)).Identity;
        await _registry.Append(_middle.SerialNumber, new FederationCertificateRevoked(identity, "test"));

        using var otherKey = NewKey();
        _fromTheOldest = await _authority.Renew(_oldest.RawData, Csr(otherKey));
    }

    void Destroy()
    {
        _oldest.Dispose();
        _middle.Dispose();
    }

    [Fact] void should_have_failed_to_revoke() => _failed.ShouldBeTrue();
    [Fact] void should_refuse_the_oldest_certificate_with_another_key() => _fromTheOldest.Outcome.ShouldEqual(FederationIssuanceOutcome.Rejected);
}
