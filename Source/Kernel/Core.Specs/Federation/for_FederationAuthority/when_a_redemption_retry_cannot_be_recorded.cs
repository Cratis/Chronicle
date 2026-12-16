// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;

namespace Cratis.Chronicle.Federation.for_FederationAuthority;

public class when_a_redemption_retry_cannot_be_recorded : given.a_federation_authority
{
    FederationIssuance _first;
    FederationIssuance _third;
    ECDsa _key;
    bool _failed;

    async Task Because()
    {
        var code = await Enroll();
        _key = NewKey();
        _first = await _authority.Redeem(code.EnrollmentId, code.Secret, Csr(_key));

        _registry.FailAppend = @event => @event is FederationCertificateIssued ? new FederationEventAppendFailed("x", "down") : null;
        try
        {
            await _authority.Redeem(code.EnrollmentId, code.Secret, Csr(_key));
        }
        catch (FederationEventAppendFailed)
        {
            _failed = true;
        }

        _registry.FailAppend = null;
        _third = await _authority.Redeem(code.EnrollmentId, code.Secret, Csr(_key));
        _key.Dispose();
    }

    [Fact] void should_fail_the_retry() => _failed.ShouldBeTrue();
    [Fact] void should_not_have_revoked_the_earlier_certificate_for_it() => _registry.Appended.Count(_ => _.Event is FederationCertificateRevoked).ShouldEqual(1);
    [Fact] void should_answer_the_next_retry() => _third.Outcome.ShouldEqual(FederationIssuanceOutcome.Issued);
    [Fact] void should_have_issued_the_first() => _first.Outcome.ShouldEqual(FederationIssuanceOutcome.Issued);
}
