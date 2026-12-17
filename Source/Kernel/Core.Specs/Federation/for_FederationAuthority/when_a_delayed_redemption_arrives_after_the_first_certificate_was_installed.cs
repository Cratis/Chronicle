// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationAuthority;

public class when_a_delayed_redemption_arrives_after_the_first_certificate_was_installed : given.a_peer_admission
{
    FederationIssuance _first;
    FederationIssuance _retry;

    async Task Because()
    {
        await SetPolicy();
        var code = await Enroll();
        using var key = NewKey();
        var request = Csr(key);

        // The other silo reads the unspent code, but does not reach the claim until the first answer was installed.
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _registry.OnFindEnrollment = () => resume.Task;
        var delayed = Create(_options).Redeem(code.EnrollmentId, code.Secret, request);
        _registry.OnFindEnrollment = null;

        var identities = new given.FakeEnrolledIdentities();
        try
        {
            _first = await _authority.Redeem(code.EnrollmentId, code.Secret, request);
            using var certificate = CertificateOf(_first);
            await identities.Install(key, certificate, _keys.Authority, _first.Endpoint, FederationIssuanceReasons.Enrollment);
        }
        finally
        {
            resume.SetResult();
        }

        _retry = await delayed;
        var installed = (await identities.Get())!;
        using var installedCertificate = installed.Certificate;
        using var authority = installed.Authority;
        _admitted = await Admit(installedCertificate);
    }

    [Fact] void should_return_the_same_issuance_to_the_delayed_request() => _retry.ShouldEqual(_first);
    [Fact] void should_still_admit_the_installed_certificate() => _admitted.IsAdmitted.ShouldBeTrue();
}
