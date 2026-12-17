// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography.X509Certificates;

namespace Cratis.Chronicle.Federation.for_FederationAuthority;

public class when_a_renewal_is_retried_after_revoking_the_older_certificate_failed : given.a_federation_authority
{
    FederationIssuance _retry;
    FederationIssuedCertificateState _oldest;
    X509Certificate2 _middle;
    X509Certificate2 _oldestCertificate;

    async Task Because()
    {
        var code = await Enroll("acme", "prod");
        var (original, originalKey) = await Redeem(code);
        originalKey.Dispose();
        _oldestCertificate = CertificateOf(original);

        _time.Advance(TimeSpan.FromDays(8));
        using var firstKey = NewKey();
        _middle = CertificateOf(await _authority.Renew(_oldestCertificate.RawData, Csr(firstKey)));

        // The replacement is recorded, but revoking the oldest certificate is not.
        _registry.FailAppend = @event => @event is FederationCertificateRevoked ? new FederationEventAppendFailed("x", "down") : null;
        using var key = NewKey();
        try
        {
            await _authority.Renew(_middle.RawData, Csr(key));
        }
        catch (FederationEventAppendFailed)
        {
        }

        _registry.FailAppend = null;
        _retry = await _authority.Renew(_middle.RawData, Csr(key));
        _oldest = await _registry.FindIssuedCertificate(_oldestCertificate.SerialNumber);
    }

    void Destroy()
    {
        _middle.Dispose();
        _oldestCertificate.Dispose();
    }

    [Fact] void should_answer_the_retry_with_the_recorded_certificate() => _retry.Outcome.ShouldEqual(FederationIssuanceOutcome.Issued);
    [Fact] void should_finish_revoking_the_older_certificate() => _oldest.Revoked.ShouldBeTrue();
}
