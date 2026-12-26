// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationAuthority;

public class when_the_certificate_that_was_renewed_shares_a_second_with_its_replacement : given.a_federation_authority
{
    const int Rounds = 8;

    readonly List<FederationIssuance> _rotations = [];

    async Task Because()
    {
        // Serial numbers are random, so several rounds meet both orders of the tie. The replacement renews again with a fresh key and must never
        // take its own predecessor for a replacement of itself.
        for (var round = 0; round < Rounds; round++)
        {
            var code = await Enroll($"acme{round}", "prod");
            var (original, originalKey) = await Redeem(code);
            originalKey.Dispose();
            using var originalCertificate = CertificateOf(original);

            using var firstKey = NewKey();
            var first = await _authority.Renew(originalCertificate.RawData, Csr(firstKey));
            using var firstCertificate = CertificateOf(first);

            using var secondKey = NewKey();
            _rotations.Add(await _authority.Renew(firstCertificate.RawData, Csr(secondKey)));
        }
    }

    [Fact] void should_rotate_to_a_fresh_key() => _rotations.TrueForAll(_ => _.Outcome == FederationIssuanceOutcome.Issued).ShouldBeTrue();
}
