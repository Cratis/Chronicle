// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures;

[PerFactSpecificationLifecycle]
public class when_enforcing_the_pending_cap : given.a_parking_futures_grain
{
    [Theory]
    [InlineData(true, false, 3)]
    [InlineData(true, true, 5)]
    [InlineData(false, false, 5)]
    public async Task should_park_one_batch_of_the_oldest_only_while_parking_is_active(bool enabled, bool isBelowTheFloor, int expectedPending)
    {
        var futures = new[] { Reference(5, 10), Reference(3, 50), Reference(9, 50), Reference(2, 50), Reference(1, 0) };
        var grain = await Activate(enabled, cap: 1, batchSize: 2, release: isBelowTheFloor ? _belowTheFloor : null);
        foreach (var future in futures)
        {
            await grain.AddFutureReference(future, pinned: false);
        }

        (await grain.EnforcePendingCap(_currentSequence)).ShouldEqual(expectedPending);

        var parked = await Parked();
        parked.Select(row => row.Future.Event.Context.SequenceNumber.Value).Order().ShouldEqual(expectedPending == 3 ? [2UL, 3UL] : []);
        parked.All(row => row.Reason == ParkReason.PendingCapExceeded).ShouldBeTrue();
        (parked.Length + (await Pending()).Length).ShouldEqual(futures.Length);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public async Task should_park_nothing_at_or_below_the_cap(int cap)
    {
        var grain = await Activate(cap: cap);
        await grain.AddFutureReference(Reference(1, 10), pinned: false);
        await grain.AddFutureReference(Reference(2), pinned: false);

        (await grain.EnforcePendingCap(_currentSequence)).ShouldEqual(2);
        (await Parked()).ShouldBeEmpty();
    }

    [Fact]
    public async Task should_park_the_others_when_one_cannot_be_read()
    {
        var unreadable = Future(1, 20);
        var readable = Future(2, 10);
        Append(readable);
        _unreadable = 1;
        _readFailure = new InvalidOperationException();
        var grain = await Activate(cap: 0);
        await grain.AddFuture(unreadable);
        await grain.AddFuture(readable);

        (await grain.EnforcePendingCap(_currentSequence)).ShouldEqual(1);

        (await Pending()).Single().Id.ShouldEqual(unreadable.Id);
        (await Parked()).Single().Future.Id.ShouldEqual(readable.Id);
    }
}
