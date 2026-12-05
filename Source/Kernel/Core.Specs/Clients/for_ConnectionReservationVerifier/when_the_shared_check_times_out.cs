// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Clients.for_ConnectionReservationVerifier;

public class when_the_shared_check_times_out : given.a_reservation_check
{
    ConnectionAccessOutcome[] _outcomes;
    ConnectionAccessOutcome _subsequent;

    void Establish() => _reservation.IsHeldBy(Alice).Returns(_pending.Task, Task.FromResult(true));

    async Task Because()
    {
        var first = Verify(Id, Alice).AsTask();
        var second = Verify(Id, Alice).AsTask();
        await _sharedClock.Created.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
        _sharedClock.Expire();
        _outcomes = await Task.WhenAll(first, second);
        _subsequent = await Verify(Id, Alice);
    }

    [Fact] void should_use_the_configured_cluster_deadline() => _sharedClock.DueTime.ShouldEqual(SharedTimeout);
    [Fact] void should_report_unverifiable_to_every_waiter() => Assert.All(_outcomes, outcome => outcome.ShouldEqual(ConnectionAccessOutcome.Unverifiable));
    [Fact] void should_check_again_on_the_next_request() => _subsequent.ShouldEqual(ConnectionAccessOutcome.Granted);
}
