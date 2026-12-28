// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationAuthority;

public class when_certificates_are_issued_in_the_same_second : given.a_federation_authority
{
    const int Rounds = 8;

    readonly List<FederationIssuance> _otherKeyAfterRenewal = [];
    readonly List<FederationIssuance> _sameKeyAfterRenewal = [];
    readonly List<FederationIssuedCertificateState> _recorded = [];

    async Task Because()
    {
        // The serial numbers are random, so several rounds make it near certain that both orders of a tie are met.
        for (var round = 0; round < Rounds; round++)
        {
            var code = await Enroll($"acme{round}", "prod");
            var (original, originalKey) = await Redeem(code);
            originalKey.Dispose();
            using var originalCertificate = CertificateOf(original);

            using var renewalKey = NewKey();
            var renewed = await _authority.Renew(originalCertificate.RawData, Csr(renewalKey));
            using var renewedCertificate = CertificateOf(renewed);

            // The predecessor asks again with another key, which the replacement it already has does not answer.
            using var otherKey = NewKey();
            _otherKeyAfterRenewal.Add(await _authority.Renew(originalCertificate.RawData, Csr(otherKey)));

            // The same key is the retry of a lost answer.
            _sameKeyAfterRenewal.Add(await _authority.Renew(originalCertificate.RawData, Csr(renewalKey)));
            _recorded.Add((await _registry.FindIssuedCertificate(renewedCertificate.SerialNumber))!);
            _recorded.Add((await _registry.FindIssuedCertificate(originalCertificate.SerialNumber))!);
        }
    }

    [Fact] void should_refuse_the_predecessor_asking_with_another_key() => _otherKeyAfterRenewal.TrueForAll(_ => _.Equals(FederationIssuance.Rejected)).ShouldBeTrue();
    [Fact] void should_answer_the_retry_of_the_same_key() => _sameKeyAfterRenewal.TrueForAll(_ => _.Outcome == FederationIssuanceOutcome.Issued).ShouldBeTrue();
    [Fact] void should_have_recorded_the_renewal_as_replacing_the_certificate_that_was_presented() => _recorded.Count(_ => _.Reason == FederationIssuanceReasons.Renewal && _.PredecessorSerial is not null).ShouldEqual(Rounds);
}
