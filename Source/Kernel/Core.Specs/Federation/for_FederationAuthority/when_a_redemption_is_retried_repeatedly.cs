// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;

namespace Cratis.Chronicle.Federation.for_FederationAuthority;

public class when_a_redemption_is_retried_repeatedly : given.a_federation_authority
{
    FederationIssuance _retryInsideTheGrace;
    FederationIssuance _retryAfterTheFirstGraceEnded;
    ECDsa _key;

    async Task Because()
    {
        var code = await Enroll();
        _key = NewKey();
        await _authority.Redeem(code.EnrollmentId, code.Secret, Csr(_key));

        _time.Advance(TimeSpan.FromDays(5));
        _retryInsideTheGrace = await _authority.Redeem(code.EnrollmentId, code.Secret, Csr(_key));

        // Seven days after the first answer. The retry at day five must not have restarted the grace.
        _time.Advance(TimeSpan.FromDays(3));
        _retryAfterTheFirstGraceEnded = await _authority.Redeem(code.EnrollmentId, code.Secret, Csr(_key));
        _key.Dispose();
    }

    [Fact] void should_answer_a_retry_inside_the_grace() => _retryInsideTheGrace.Outcome.ShouldEqual(FederationIssuanceOutcome.Issued);
    [Fact] void should_refuse_a_retry_once_the_grace_measured_from_the_first_answer_has_ended() => _retryAfterTheFirstGraceEnded.ShouldEqual(FederationIssuance.Rejected);
}
