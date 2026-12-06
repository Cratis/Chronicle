// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Clients.for_ConnectionReservationVerifier;

public class when_pending_checks_share_a_grain_reply : given.a_reservation_check
{
    [Theory]
    [InlineData(true, ConnectionAccessOutcome.Granted)]
    [InlineData(false, ConnectionAccessOutcome.Denied)]
    [InlineData(null, ConnectionAccessOutcome.Unverifiable)]
    async Task should_share_the_outcome_only_until_the_check_finishes(bool? held, ConnectionAccessOutcome expected)
    {
        var nextHeld = held != true;
        _reservation.IsHeldBy(Alice).Returns(_pending.Task, Task.FromResult(nextHeld));
        var first = Verify(Id, Alice).AsTask();
        var second = Verify(Id, Alice).AsTask();
        if (held is { } result)
        {
            _pending.SetResult(result);
        }
        else
        {
            _pending.SetException(new InvalidOperationException());
        }

        var outcomes = await Task.WhenAll(first, second);
        Assert.All(outcomes, outcome => outcome.ShouldEqual(expected));
        await _reservation.Received(1).IsHeldBy(Alice);

        var subsequent = await Verify(Id, Alice);
        subsequent.ShouldEqual(nextHeld ? ConnectionAccessOutcome.Granted : ConnectionAccessOutcome.Denied);
        await _reservation.Received(2).IsHeldBy(Alice);
    }
}
