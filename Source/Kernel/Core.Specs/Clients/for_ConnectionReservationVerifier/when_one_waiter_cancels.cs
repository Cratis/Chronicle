// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Clients.for_ConnectionReservationVerifier;

public class when_one_waiter_cancels : given.a_reservation_check
{
    Exception _error;
    ConnectionAccessOutcome _otherResult;

    async Task Because()
    {
        using var cancellation = new CancellationTokenSource();
        var cancelled = Verify(Id, Alice, cancellationToken: cancellation.Token).AsTask();
        var other = Verify(Id, Alice).AsTask();
        await cancellation.CancelAsync();
        _error = await Catch.Exception(async () => await cancelled);
        _pending.SetResult(true);
        _otherResult = await other;
    }

    [Fact] void should_propagate_cancellation_to_that_waiter() => (_error is OperationCanceledException).ShouldBeTrue();
    [Fact] void should_allow_the_other_waiter_to_finish() => _otherResult.ShouldEqual(ConnectionAccessOutcome.Granted);
    [Fact] async Task should_make_one_grain_call() => await _reservation.Received(1).IsHeldBy(Alice);
}
