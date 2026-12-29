// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures.when_readmitting_parked_futures;

[PerFactSpecificationLifecycle]
public class that_are_references : given.a_parking_futures_grain
{
    [Fact]
    public async Task should_move_the_requested_future_to_pending_and_restart_its_age()
    {
        var requested = Reference(1, 90_000);
        await Park(requested, Reference(2, 90_000));
        var grain = await Activate();

        (await grain.Readmit([requested.Id, requested.Id, ProjectionFutureId.New()], _currentSequence)).ShouldEqual(new ReadmitResult(1, 1, 1));

        (await grain.GetFuturesWithReferences()).Single().Id.ShouldEqual(requested.Id);
        (await Pending()).Single().Created.ShouldEqual(given.FuturesTelemetry.Now);
        (await grain.ReportRetryFailed(requested.Id, _currentSequence)).ShouldBeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_remove_a_parked_copy_of_an_event_that_is_already_pending(bool explicitlyRequested)
    {
        var parked = Reference(1);
        var pending = Reference(1);
        await Park(parked);
        await _persisted.Save(_projectionId, pending);
        var grain = await Activate();

        var result = explicitlyRequested
            ? await grain.Readmit([parked.Id], _currentSequence)
            : await grain.ReadmitNext(1, ReadmitSource.Automatic, _currentSequence);

        result.ShouldEqual(new ReadmitResult(0, 1, 0));
        (await Pending()).Single().Id.ShouldEqual(pending.Id);
        (await Parked()).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(1, 10, 10, 1)]
    [InlineData(10, 2, 10, 2)]
    [InlineData(10, 10, 3, 2)]
    [InlineData(10, 10, 1, 0)]
    [InlineData(10, 10, 0, 0)]
    public async Task should_stay_within_the_request_the_batch_and_the_cap(int max, int batchSize, int cap, int expected)
    {
        await Park(Reference(1), Reference(2), Reference(3));
        await _persisted.Save(_projectionId, Reference(4));
        var grain = await Activate(cap: cap, batchSize: batchSize);

        (await grain.ReadmitNext(max, ReadmitSource.Automatic, _currentSequence)).ShouldEqual(new ReadmitResult(expected, 0, 3 - expected));

        (await Pending()).Length.ShouldEqual(1 + expected);
    }

    [Theory]
    [InlineData(1, 10, 1)]
    [InlineData(10, 10, 3)]
    [InlineData(10, 2, 2)]
    [InlineData(10, 0, 0)]
    public async Task should_apply_the_same_limits_to_requested_futures_and_count_the_rest_as_skipped(int batchSize, int cap, int expected)
    {
        var futures = new[] { Reference(1), Reference(2), Reference(3) };
        await Park(futures);
        var grain = await Activate(cap: cap, batchSize: batchSize);

        (await grain.Readmit([.. futures.Select(future => future.Id), ProjectionFutureId.New()], _currentSequence))
            .ShouldEqual(new ReadmitResult(expected, 4 - expected, 3 - expected));

        (await Pending()).Length.ShouldEqual(expected);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_not_be_limited_by_the_cap_while_parking_is_not_active(bool isBelowTheFloor)
    {
        await Park(Reference(1), Reference(2));
        var grain = await Activate(enabled: isBelowTheFloor, cap: 0, release: isBelowTheFloor ? _belowTheFloor : null);

        (await grain.ReadmitNext(10, ReadmitSource.Operator, _currentSequence)).ShouldEqual(new ReadmitResult(2, 0, 0));
    }
}
