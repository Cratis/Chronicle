// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Clients.for_ConnectionReservationVerifier;

public class when_checks_differ_by_connection_or_owner : given.a_reservation_check
{
    const string OtherId = "another-connection";
    static readonly ConnectionOwner _bob = new("issuer", "bob");
    ConnectionAccessOutcome _aliceResult;
    ConnectionAccessOutcome _bobResult;
    ConnectionAccessOutcome _otherResult;

    void Establish()
    {
        var otherReservation = Substitute.For<IConnectionReservation>();
        _factory.GetGrain<IConnectionReservation>(OtherId).Returns(otherReservation);
        otherReservation.IsHeldBy(Alice).Returns(false);
        _reservation.IsHeldBy(_bob).Returns(false);
    }

    async Task Because()
    {
        var alice = Verify(Id, Alice).AsTask();
        var bob = Verify(Id, _bob).AsTask();
        var other = Verify(OtherId, Alice).AsTask();
        _pending.SetResult(true);
        _aliceResult = await alice;
        _bobResult = await bob;
        _otherResult = await other;
    }

    [Fact] void should_grant_the_holder() => _aliceResult.ShouldEqual(ConnectionAccessOutcome.Granted);
    [Fact] void should_deny_another_owner_of_the_same_connection() => _bobResult.ShouldEqual(ConnectionAccessOutcome.Denied);
    [Fact] void should_deny_the_same_owner_of_another_connection() => _otherResult.ShouldEqual(ConnectionAccessOutcome.Denied);
}
