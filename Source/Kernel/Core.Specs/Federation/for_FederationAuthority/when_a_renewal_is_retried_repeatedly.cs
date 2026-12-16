// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationAuthority;

public class when_a_renewal_is_retried_repeatedly : given.a_federation_authority
{
    FederationIssuance _first;
    FederationIssuance _retryInsideTheGrace;
    FederationIssuance _retryAfterTheFirstGraceEnded;
    int _eventsAppendedByRetry;

    async Task Because()
    {
        var code = await Enroll("acme", "prod");
        var (original, originalKey) = await Redeem(code);
        originalKey.Dispose();
        using var originalCertificate = CertificateOf(original);

        _time.Advance(TimeSpan.FromDays(1));
        using var key = NewKey();
        _first = await _authority.Renew(originalCertificate.RawData, Csr(key));
        var eventsBeforeRetry = _registry.Appended.Count;

        _time.Advance(TimeSpan.FromDays(5));
        _retryInsideTheGrace = await _authority.Renew(originalCertificate.RawData, Csr(key));
        _eventsAppendedByRetry = _registry.Appended.Count - eventsBeforeRetry;

        // Eight days after the first replacement. The retry at day five must not have restarted the grace.
        _time.Advance(TimeSpan.FromDays(3));
        _retryAfterTheFirstGraceEnded = await _authority.Renew(originalCertificate.RawData, Csr(key));
    }

    [Fact] void should_return_the_same_issuance_with_the_same_serial_inside_the_grace() =>
        _retryInsideTheGrace.ShouldEqual(_first with { Outcome = FederationIssuanceOutcome.Issued });
    [Fact] void should_not_issue_or_revoke_on_retry() => _eventsAppendedByRetry.ShouldEqual(0);
    [Fact] void should_refuse_a_retry_once_the_grace_measured_from_the_first_replacement_has_ended() => _retryAfterTheFirstGraceEnded.ShouldEqual(FederationIssuance.Rejected);
}
