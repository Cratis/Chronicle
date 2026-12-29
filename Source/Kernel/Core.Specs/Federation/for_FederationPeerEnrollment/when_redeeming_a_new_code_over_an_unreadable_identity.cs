// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Federation.for_FederationPeerEnrollment;

public class when_redeeming_a_new_code_over_an_unreadable_identity : given.a_peer_with_an_unreadable_identity
{
    FederationEnrollmentCreatedResult _created;
    FederationRedemption _redeemed;
    FederationEnrolledIdentity _held;

    async Task Because()
    {
        _created = await _authority.CreateEnrollment("acme", "prod");
        _redeemed = await _peer.Redeem(_created.Code);
        _held = await _identities.Get();
    }

    [Fact] void should_enroll_again() => _redeemed.AlreadyEnrolled.ShouldBeFalse();
    [Fact] void should_not_hold_the_unreadable_certificate() => _held.Serial.ShouldNotEqual(_unreadable.Serial);
    [Fact] void should_hold_the_new_certificate() => _held.Serial.ShouldEqual(_redeemed.Serial);
    [Fact] void should_hold_it_with_its_private_key() => _held.Certificate.HasPrivateKey.ShouldBeTrue();
    [Fact] void should_warn_about_the_certificate_it_replaced() => _logger.Count(LogLevel.Warning, _unreadable.Serial).ShouldEqual(1);
    [Fact] void should_warn_about_the_enrollment_it_replaced() => _logger.Count(LogLevel.Warning, _unreadable.EnrollmentId!).ShouldEqual(1);
    [Fact] void should_warn_about_the_enrollment_that_replaced_it() => _logger.Count(LogLevel.Warning, _created.Id).ShouldEqual(1);
    [Fact] void should_not_log_the_code() => _logger.Contains(_created.Code).ShouldBeFalse();
}
