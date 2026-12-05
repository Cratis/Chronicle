// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Services.Clients.for_ConnectionService.given;

namespace Cratis.Chronicle.Clients.for_ConnectionReservationVerifier;

public class when_one_waiter_times_out : given.a_reservation_check
{
    static readonly TimeSpan _waiterTimeout = TimeSpan.FromMilliseconds(100);
    ConnectionAccessOutcome _timedOutResult;
    ConnectionAccessOutcome _otherResult;

    async Task Because()
    {
        var waiterClock = new RegistrationClock();
        var timed = VerifyOnClock(Id, Alice, _waiterTimeout, waiterClock).AsTask();
        var other = Verify(Id, Alice).AsTask();
        await waiterClock.Created.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
        waiterClock.Expire();
        _timedOutResult = await timed;
        _pending.SetResult(true);
        _otherResult = await other;
    }

    [Fact] void should_report_that_the_waiter_could_not_verify_access() => _timedOutResult.ShouldEqual(ConnectionAccessOutcome.Unverifiable);
    [Fact] void should_allow_the_other_waiter_to_finish() => _otherResult.ShouldEqual(ConnectionAccessOutcome.Granted);
    [Fact] async Task should_make_one_grain_call() => await _reservation.Received(1).IsHeldBy(Alice);
}
