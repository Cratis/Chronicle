// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationAuthority;

public class when_renewing_a_certificate_that_would_no_longer_be_admitted : given.a_federation_authority
{
    FederationIssuance _olderInstance;
    FederationIssuance _currentInstance;
    FederationIssuance _ofARevokedPolicy;

    async Task Because()
    {
        using var newKey = NewKey();

        // An earlier instance of the subject still holds a certificate that was never revoked.
        var (older, olderKey) = await Redeem(await Enroll("acme", "old"));
        olderKey.Dispose();
        using var olderCertificate = CertificateOf(older);

        _time.Advance(TimeSpan.FromHours(1));
        var (current, currentKey) = await Redeem(await Enroll("acme", "new"));
        currentKey.Dispose();
        using var currentCertificate = CertificateOf(current);

        _olderInstance = await _authority.Renew(olderCertificate.RawData, Csr(newKey));
        _currentInstance = await _authority.Renew(currentCertificate.RawData, Csr(newKey));

        var (banned, bannedKey) = await Redeem(await Enroll("mallory", "prod"));
        bannedKey.Dispose();
        using var bannedCertificate = CertificateOf(banned);
        await _registry.Append("mallory", new FederationPolicySet(FederationDirection.AcceptorOutbound, "Shop", "Default", true, [], "operator"));
        await _registry.Append("mallory", new FederationPolicyRevoked("operator"));
        using var otherKey = NewKey();
        _ofARevokedPolicy = await _authority.Renew(bannedCertificate.RawData, Csr(otherKey));
    }

    [Fact] void should_refuse_the_older_instance_so_it_cannot_take_the_link_of_the_current_one() => _olderInstance.ShouldEqual(FederationIssuance.Rejected);
    [Fact] void should_renew_the_current_instance() => _currentInstance.Outcome.ShouldEqual(FederationIssuanceOutcome.Issued);
    [Fact] void should_refuse_a_subject_whose_policy_was_revoked() => _ofARevokedPolicy.ShouldEqual(FederationIssuance.Rejected);
}
