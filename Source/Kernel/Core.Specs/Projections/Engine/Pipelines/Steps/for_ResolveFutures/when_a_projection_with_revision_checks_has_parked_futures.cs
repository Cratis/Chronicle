// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

/// <summary>
/// A parked future would be lost by a write with revision checks just like a pending one.
/// </summary>
[PerFactSpecificationLifecycle]
public class when_a_projection_with_revision_checks_has_parked_futures : given.futures_that_can_be_parked
{
    void Establish()
    {
        _projection.SupportsFencedGlobalWrites.Returns(true);
        _projectionFutures.GetParkedCount().Returns(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_fail_every_event_until_they_are_gone(bool isFirstEvent)
    {
        _tracker.HasPending = isFirstEvent;

        await Assert.ThrowsAsync<FencedWriteNotSupportedException>(() => Handle(_parentEventType));
        await Assert.ThrowsAsync<FencedWriteNotSupportedException>(() => Handle(_parentEventType));

        _projectionFutures.GetParkedCount().Returns(0);
        await Handle(_parentEventType);
    }

    [Fact]
    public async Task should_fail_the_event_when_they_cannot_be_counted()
    {
        _projectionFutures.GetParkedCount().Returns(Task.FromException<int>(new TimeoutException()));

        await Assert.ThrowsAsync<TimeoutException>(() => Handle(_parentEventType));
    }

    [Fact]
    public async Task should_not_count_again_after_there_were_none()
    {
        _projectionFutures.GetParkedCount().Returns(0);

        await Handle(_parentEventType);
        await Handle(_parentEventType);

        await _projectionFutures.Received(1).GetParkedCount();
    }

    [Fact]
    public async Task should_count_again_when_futures_can_be_parked_without_waiting_first()
    {
        _parking = ParkingWith(enabled: true, pendingCap: 0);
        CreateStep();
        _projectionFutures.GetParkedCount().Returns(0);
        await Handle(_parentEventType);

        _projectionFutures.GetParkedCount().Returns(1);

        await Assert.ThrowsAsync<FencedWriteNotSupportedException>(() => Handle(_parentEventType));
    }

    [Fact]
    public async Task should_not_count_while_a_silo_cannot_park()
    {
        RunTheClusterAt(ClusterReleaseBoundary.ProjectionFutureReferences);

        await Handle(_parentEventType);

        await _projectionFutures.DidNotReceive().GetParkedCount();
    }

    [Fact]
    public async Task should_not_count_for_a_projection_without_revision_checks()
    {
        _projection.SupportsFencedGlobalWrites.Returns(false);

        await Handle(_parentEventType);

        await _projectionFutures.DidNotReceive().GetParkedCount();
    }
}
