// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures;

[PerFactSpecificationLifecycle]
public class when_reporting_a_future_that_does_not_apply : given.a_parking_futures_grain
{
    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    public async Task should_park_it_whatever_its_age_while_parking_is_active(bool enabled, bool isBelowTheFloor, bool shouldPark)
    {
        var future = Reference(1);
        var grain = await Activate(enabled, release: isBelowTheFloor ? _belowTheFloor : null);
        await grain.AddFutureReference(future, pinned: false);

        (await grain.ReportNotApplicable(future.Id, ParkReason.ChildPathNotFound, _currentSequence)).ShouldEqual(shouldPark);

        (await Parked()).Select(parked => parked.Reason).ShouldEqual(shouldPark ? [ParkReason.ChildPathNotFound] : []);
        (await grain.GetFuturesWithReferences()).Count().ShouldEqual(shouldPark ? 0 : 1);
    }
}
