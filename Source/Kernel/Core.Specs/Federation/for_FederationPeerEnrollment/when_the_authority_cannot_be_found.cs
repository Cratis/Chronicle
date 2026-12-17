// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationPeerEnrollment;

public class when_the_authority_cannot_be_found : given.a_peer_enrollment
{
    Exception _refused;
    (string Reason, DateTimeOffset StagedAt)? _pendingAfterTheFailedDiscovery;
    bool _renewed;

    async Task Because()
    {
        await _peer.Redeem((await _authority.CreateEnrollment("acme", "prod")).Code);

        // A second code from another authority cannot be verified, so nothing is staged for it.
        _time.Advance(TimeSpan.FromDays(8));
        var code = (await _authority.CreateEnrollment("acme", "other")).Code;
        FederationEnrollmentCode.TryParse(code, out var parsed).ShouldBeTrue();
        var fromAnotherAuthority = (parsed with { AuthorityFingerprint = new string('0', parsed.AuthorityFingerprint.Length) }).Format();
        _transport.PresentsAnotherAuthority = true;
        _refused = await Catch.Exception(() => _peer.Redeem(fromAnotherAuthority));
        _transport.PresentsAnotherAuthority = false;
        _pendingAfterTheFailedDiscovery = _identities.Pending;

        _renewed = await _peer.RenewIfDue();
    }

    [Fact] void should_refuse_the_enrollment() => _refused.ShouldBeOfExactType<InvalidFederationEnrollment>();
    [Fact] void should_leave_the_pending_slot_empty() => _pendingAfterTheFailedDiscovery.ShouldBeNull();
    [Fact] void should_still_renew() => _renewed.ShouldBeTrue();
}
