// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationAuthority;

public class when_retrying_a_legacy_redemption_without_a_recorded_certificate : given.a_federation_authority
{
    string _legacySerial;
    FederationIssuance _retry;
    bool _failed;
    bool _legacyRevokedAfterFailure;
    string _revokedSerial;

    async Task Because()
    {
        var code = await Enroll();
        using var key = NewKey();
        var request = Csr(key);
        var identity = FederationIdentities.Create("example", "acme", "prod");
        var now = _time.GetUtcNow();
        using var legacy = FederationCertificateAuthority.IssueClient(_keys.Authority, request, identity, now.AddMinutes(-5), now.AddDays(14));
        _legacySerial = legacy.SerialNumber;
        await _registry.ClaimRedemption(code.EnrollmentId, _legacySerial);
        await _registry.Append(_legacySerial, new FederationCertificateIssued(
            code.EnrollmentId,
            "acme",
            "prod",
            identity,
            new(legacy.NotBefore),
            new(legacy.NotAfter),
            FederationIssuanceReasons.Enrollment,
            $"enrollment:{code.EnrollmentId}",
            FederationCertificateAuthority.RequestKey(request)));

        _registry.FailAppend = @event => @event is FederationCertificateIssued ? new FederationEventAppendFailed("x", "down") : null;
        try
        {
            await _authority.Redeem(code.EnrollmentId, code.Secret, request);
        }
        catch (FederationEventAppendFailed)
        {
            _failed = true;
        }

        _legacyRevokedAfterFailure = (await _registry.FindIssuedCertificate(_legacySerial))!.Revoked;
        _registry.FailAppend = null;
        _retry = await _authority.Redeem(code.EnrollmentId, code.Secret, request);
        _revokedSerial = _registry.Appended.Single(_ => _.Event is FederationCertificateRevoked).EventSourceId;
    }

    [Fact] void should_fail_when_the_replacement_cannot_be_recorded() => _failed.ShouldBeTrue();
    [Fact] void should_not_revoke_the_legacy_certificate_on_failure() => _legacyRevokedAfterFailure.ShouldBeFalse();
    [Fact] void should_issue_a_replacement_for_the_legacy_certificate() => _retry.Outcome.ShouldEqual(FederationIssuanceOutcome.Issued);
    [Fact] void should_give_the_replacement_a_new_serial() => _retry.Serial.ShouldNotEqual(_legacySerial);
    [Fact] void should_revoke_the_legacy_certificate_after_replacing_it() => _revokedSerial.ShouldEqual(_legacySerial);
}
