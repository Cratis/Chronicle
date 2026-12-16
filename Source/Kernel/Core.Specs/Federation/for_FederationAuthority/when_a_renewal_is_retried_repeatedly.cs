// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Cratis.Chronicle.Federation.for_FederationAuthority;

public class when_a_renewal_is_retried_repeatedly : given.a_federation_authority
{
    FederationIssuance _retryInsideTheGrace;
    FederationIssuance _retryAfterTheFirstGraceEnded;
    X509Certificate2 _original;
    ECDsa _key;

    async Task Because()
    {
        var code = await Enroll("acme", "prod");
        var (original, originalKey) = await Redeem(code);
        originalKey.Dispose();
        _original = CertificateOf(original);

        _time.Advance(TimeSpan.FromDays(1));
        _key = NewKey();
        await _authority.Renew(_original.RawData, Csr(_key));

        _time.Advance(TimeSpan.FromDays(5));
        _retryInsideTheGrace = await _authority.Renew(_original.RawData, Csr(_key));

        // Eight days after the first replacement. The retry at day five must not have restarted the grace.
        _time.Advance(TimeSpan.FromDays(3));
        _retryAfterTheFirstGraceEnded = await _authority.Renew(_original.RawData, Csr(_key));
    }

    void Destroy()
    {
        _original.Dispose();
        _key.Dispose();
    }

    [Fact] void should_answer_a_retry_inside_the_grace() => _retryInsideTheGrace.Outcome.ShouldEqual(FederationIssuanceOutcome.Issued);
    [Fact] void should_refuse_a_retry_once_the_grace_measured_from_the_first_replacement_has_ended() => _retryAfterTheFirstGraceEnded.ShouldEqual(FederationIssuance.Rejected);
}
