// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationEnrollmentStatus;

public class when_the_authority_denies_the_link : given.an_enrolled_kernel_with_a_dialer_session
{
    FederationEnrollmentStatus _denied;
    FederationEnrollmentStatus _recovered;

    async Task Because()
    {
        _dial.RecordDialDenied(FederationDialDirection.Pull);
        _denied = await Read();
        _dial.RecordDialExchange(FederationDialDirection.Pull);
        _recovered = await Read();
    }

    [Fact] void should_report_it_as_denied() => _denied.Denied.ShouldBeTrue();
    [Fact] void should_not_be_connected() => _denied.Connected.ShouldBeFalse();
    [Fact] void should_clear_it_when_an_exchange_succeeds() => _recovered.Denied.ShouldBeFalse();
}
