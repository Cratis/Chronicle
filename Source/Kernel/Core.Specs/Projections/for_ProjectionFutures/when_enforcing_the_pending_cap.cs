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
    public async Task should_park_a_newer_reference_when_the_oldest_cannot_be_read()
    {
        var unreadable = Future(1, 20);
        var reference = Reference(2, 10);
        _unreadable = 1;
        _readFailure = new InvalidOperationException();
        var grain = await Activate(cap: 1);
        await grain.AddFuture(unreadable);
        await grain.AddFutureReference(reference, pinned: false);

        (await grain.EnforcePendingCap(_currentSequence)).ShouldEqual(1);

        (await Pending()).Single().ShouldEqual(unreadable);
        (await Parked()).Single().Future.Id.ShouldEqual(reference.Id);
    }

    [Fact]
    public async Task should_wait_after_a_failed_read_and_then_try_the_failed_one_last()
    {
        _unreadable = 1;
        _readFailure = new InvalidOperationException();
        var grain = await ActivateAboveTheCap();

        (await grain.EnforcePendingCap(_currentSequence)).ShouldEqual(3);
        SequenceNumbersRead.ShouldEqual([1UL]);
        (await ParkedSequenceNumbers()).ShouldEqual([4UL]);

        _clock.Advance(_reprobeInterval - TimeSpan.FromSeconds(1));
        (await grain.EnforcePendingCap(_currentSequence)).ShouldEqual(3);
        SequenceNumbersRead.ShouldEqual([1UL]);

        _clock.Advance(TimeSpan.FromSeconds(1));
        (await grain.EnforcePendingCap(_currentSequence)).ShouldEqual(1);
        SequenceNumbersRead.ShouldEqual([1UL, 2UL, 3UL, 1UL]);
        (await ParkedSequenceNumbers()).ShouldEqual([2UL, 3UL, 4UL]);
    }

    [Fact]
    public async Task should_stop_reading_after_five_seconds_and_still_park_references()
    {
        _onRead = () => _clock.Advance(TimeSpan.FromSeconds(3));
        var grain = await ActivateAboveTheCap();

        (await grain.EnforcePendingCap(_currentSequence)).ShouldEqual(1);
        SequenceNumbersRead.ShouldEqual([1UL, 2UL]);
        (await ParkedSequenceNumbers()).ShouldEqual([1UL, 2UL, 4UL]);

        (await grain.EnforcePendingCap(_currentSequence)).ShouldEqual(0);
        SequenceNumbersRead.ShouldEqual([1UL, 2UL, 3UL]);
    }

    async Task<ProjectionFutures> ActivateAboveTheCap()
    {
        var grain = await Activate(cap: 0);
        foreach (var future in new[] { Future(1, 40), Future(2, 30), Future(3, 20) })
        {
            Append(future);
            await grain.AddFuture(future);
        }

        await grain.AddFutureReference(Reference(4, 10), pinned: false);
        return grain;
    }

    async Task<IEnumerable<ulong>> ParkedSequenceNumbers() =>
        (await Parked()).Select(row => row.Future.Event.Context.SequenceNumber.Value).Order();
}
