// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures;

[PerFactSpecificationLifecycle]
public class when_storage_does_not_confirm_a_parked_future : given.a_parking_futures_grain
{
    [Fact]
    public async Task should_follow_storage_when_another_activation_resolved_the_future_first()
    {
        var future = Future(1);
        var grain = await Activate();
        await grain.AddFuture(future);
        Append(future);
        _onRead = () => _persisted.Remove(_projectionId, future.Id).GetAwaiter().GetResult();

        (await grain.ReportNotApplicable(future.Id, ParkReason.ChildPathNotFound, _currentSequence)).ShouldBeTrue();

        (await grain.GetFutures()).ShouldBeEmpty();
        (await grain.GetParkedCount()).ShouldEqual(0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_follow_storage_when_the_write_throws(bool isWritten)
    {
        var future = Reference(1);
        var isAttempted = false;
        var persisted = Substitute.For<IProjectionFuturesStorage>();
        persisted.GetForProjection(_projectionId).Returns(_ => isAttempted && isWritten ? [] : [future]);
        persisted.CountParked(_projectionId).Returns(_ => isAttempted && isWritten ? 1 : 0);
        persisted.Park(_projectionId, future.Id, ParkReason.ChildPathNotFound, Arg.Any<DateTimeOffset>()).Returns(_ =>
        {
            isAttempted = true;
            return Task.FromException<int>(new InvalidOperationException());
        });
        var grain = await Activate(persisted: persisted);

        (await grain.ReportNotApplicable(future.Id, ParkReason.ChildPathNotFound, _currentSequence)).ShouldEqual(isWritten);

        (await grain.GetFuturesWithReferences()).Select(pending => pending.Id).ShouldEqual(isWritten ? [] : [future.Id]);
    }

    [Fact]
    public async Task should_write_only_once_above_the_cap_when_the_write_throws()
    {
        var persisted = Substitute.For<IProjectionFuturesStorage>();
        persisted.GetForProjection(_projectionId).Returns([Reference(1), Reference(2), Reference(3)]);
        persisted.Park(_projectionId, Arg.Any<ProjectionFutureId>(), Arg.Any<ParkReason>(), Arg.Any<DateTimeOffset>())
            .Returns(Task.FromException<int>(new InvalidOperationException()));
        var grain = await Activate(cap: 0, persisted: persisted);

        (await grain.EnforcePendingCap(_currentSequence)).ShouldEqual(3);

        await persisted.Received(1).Park(_projectionId, Arg.Any<ProjectionFutureId>(), ParkReason.PendingCapExceeded, Arg.Any<DateTimeOffset>());
    }
}
