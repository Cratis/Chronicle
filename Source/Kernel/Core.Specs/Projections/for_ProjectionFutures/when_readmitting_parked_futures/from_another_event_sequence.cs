// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures.when_readmitting_parked_futures;

[PerFactSpecificationLifecycle]
public class from_another_event_sequence : given.a_parking_futures_grain
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_skip_it_until_the_projection_moves_back(bool byId)
    {
        var future = Reference(1, eventSequenceId: _otherSequence);
        await Park(future);
        var grain = await Activate();

        var skipped = byId
            ? await grain.Readmit([future.Id], _currentSequence)
            : await grain.ReadmitNext(10, ReadmitSource.Operator, _currentSequence);

        skipped.ShouldEqual(new ReadmitResult(0, 1, 1));
        var listing = (await grain.GetParked(0, 10)).Single();
        listing.Reason.ShouldEqual(ParkReason.RetryFailedAfterAge);
        listing.GetReasonFor(_currentSequence).ShouldEqual(ParkReason.EventSequenceChanged);
        listing.GetReasonFor(_otherSequence).ShouldEqual(ParkReason.RetryFailedAfterAge);
        (await grain.Readmit([future.Id], _otherSequence)).ShouldEqual(new ReadmitResult(1, 0, 0));
    }

    [Fact]
    public async Task should_not_hold_up_the_futures_behind_the_skipped_ones()
    {
        var futures = Enumerable.Range(1, 9).Select(number => Reference((ulong)number)).OrderBy(future => future.Id.Value).ToArray();
        var skipped = futures[..7].Select(future => future with { EventSequenceId = _otherSequence }).ToArray();
        await Park([.. skipped, .. futures[7..]]);
        var grain = await Activate(batchSize: 2);

        (await grain.ReadmitNext(2, ReadmitSource.Automatic, _currentSequence)).Readmitted.ShouldEqual(2);

        (await Pending()).Select(future => future.Id).ShouldContainOnly(futures[7].Id, futures[8].Id);
    }

    [Fact]
    public async Task should_check_a_limited_number_per_call_and_continue_in_the_next()
    {
        var futures = Enumerable.Range(1, 26).Select(number => Reference((ulong)number)).OrderBy(future => future.Id.Value).ToArray();
        await Park([.. futures[..25].Select(future => future with { EventSequenceId = _otherSequence }), futures[25]]);
        var grain = await Activate(batchSize: 2);

        (await grain.ReadmitNext(1, ReadmitSource.Automatic, _currentSequence)).ShouldEqual(new ReadmitResult(0, 20, 26));
        (await grain.ReadmitNext(1, ReadmitSource.Automatic, _currentSequence)).ShouldEqual(new ReadmitResult(1, 5, 25));
    }
}
