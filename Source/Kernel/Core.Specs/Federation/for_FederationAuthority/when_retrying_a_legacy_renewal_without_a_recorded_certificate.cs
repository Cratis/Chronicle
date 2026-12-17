// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationAuthority;

public class when_retrying_a_legacy_renewal_without_a_recorded_certificate : given.a_federation_authority
{
    string _legacySerial;
    FederationIssuance _retry;
    string _revokedSerial;

    async Task Because()
    {
        var code = await Enroll();
        var (original, originalKey) = await Redeem(code);
        originalKey.Dispose();
        using var predecessor = CertificateOf(original);

        _time.Advance(TimeSpan.FromDays(1));
        using var key = NewKey();
        var request = Csr(key);
        var now = _time.GetUtcNow();
        using var legacy = FederationCertificateAuthority.IssueClient(_keys.Authority, request, original.Identity, now.AddMinutes(-5), now.AddDays(14));
        _legacySerial = legacy.SerialNumber;
        await _registry.Append(_legacySerial, new FederationCertificateIssued(
            code.EnrollmentId,
            "acme",
            "prod",
            original.Identity,
            new(legacy.NotBefore),
            new(legacy.NotAfter),
            FederationIssuanceReasons.Renewal,
            original.Identity,
            FederationCertificateAuthority.RequestKey(request),
            predecessor.SerialNumber));

        _retry = await _authority.Renew(predecessor.RawData, request);
        _revokedSerial = _registry.Appended.Single(_ => _.Event is FederationCertificateRevoked).EventSourceId;
    }

    [Fact] void should_issue_a_replacement_for_the_legacy_certificate() => _retry.Outcome.ShouldEqual(FederationIssuanceOutcome.Issued);
    [Fact] void should_give_the_replacement_a_new_serial() => _retry.Serial.ShouldNotEqual(_legacySerial);
    [Fact] void should_revoke_the_legacy_certificate_after_replacing_it() => _revokedSerial.ShouldEqual(_legacySerial);
}
