// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures;

[PerFactSpecificationLifecycle]
public class when_reporting_a_failed_retry : given.a_parking_futures_grain
{
    [Theory]
    [InlineData(true, false, 86_400, true)]
    [InlineData(true, false, 86_399, false)]
    [InlineData(true, true, 90_000, false)]
    [InlineData(false, false, 90_000, false)]
    [InlineData(null, false, 90_000, false)]
    public async Task should_park_only_at_the_age_limit_while_parking_is_active(bool? enabled, bool isBelowTheFloor, int age, bool shouldPark)
    {
        var future = Reference(1, age);
        var grain = await Activate(enabled, release: isBelowTheFloor ? _belowTheFloor : null);
        await grain.AddFutureReference(future, pinned: false);
        var before = await grain.GetFuturesWithReferencesIfChanged(null);

        (await grain.ReportRetryFailed(future.Id, _currentSequence)).ShouldEqual(shouldPark);

        var after = await grain.GetFuturesWithReferencesIfChanged(before.Stamp);
        after.Count.ShouldEqual(shouldPark ? 0 : 1);
        (after.Stamp != before.Stamp).ShouldEqual(shouldPark);
        (await Pending()).Length.ShouldEqual(shouldPark ? 0 : 1);
        (await Parked()).Select(parked => parked.Reason).ShouldEqual(shouldPark ? [ParkReason.RetryFailedAfterAge] : []);
    }

    [Fact]
    public async Task should_not_park_a_future_that_is_already_resolved()
    {
        var future = Reference(1, 90_000);
        var grain = await Activate();
        await grain.AddFutureReference(future, pinned: false);
        await grain.ResolveFuture(future.Id);

        (await grain.ReportRetryFailed(future.Id, _currentSequence)).ShouldBeFalse();
        (await grain.GetParkedCount()).ShouldEqual(0);
    }
}
