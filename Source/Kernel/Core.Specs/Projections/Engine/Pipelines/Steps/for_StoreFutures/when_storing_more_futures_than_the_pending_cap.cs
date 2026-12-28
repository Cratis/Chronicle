// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_StoreFutures;

[PerFactSpecificationLifecycle]
public class when_storing_more_futures_than_the_pending_cap : given.a_store_futures_step
{
    const int Cap = 10;

    [Theory]
    [InlineData(Cap + 1, true, true, 1)]
    [InlineData(Cap, true, true, 0)]
    [InlineData(Cap + 1, false, true, 0)]
    [InlineData(Cap + 1, true, false, 0)]
    public async Task should_enforce_the_cap_only_above_it_and_where_parking_is_active(int pending, bool enabled, bool atTheFloor, int expected)
    {
        await Store(pending, enabled, atTheFloor);

        await _projectionFutures.Received(expected).EnforcePendingCap(_projection.EventSequenceId);
    }

    [Fact]
    public async Task should_not_fail_the_event_when_the_cap_cannot_be_enforced()
    {
        _projectionFutures.EnforcePendingCap(Arg.Any<EventSequenceId>()).Returns(Task.FromException<int>(new InvalidOperationException()));

        await Store(Cap + 1, enabled: true, atTheFloor: true);

        await _projectionFutures.Received(1).EnforcePendingCap(_projection.EventSequenceId);
        _tracker.HasPending.ShouldBeTrue();
    }

    [Fact]
    public async Task should_store_the_replayed_future_without_enforcing_the_cap()
    {
        _event = _event with { Context = _event.Context with { ObservationState = EventObservationState.Replay } };
        _context = _context with { Event = _event };

        await Store(Cap + 1, enabled: true, atTheFloor: true);

        await _projectionFutures.DidNotReceive().EnforcePendingCap(_projection.EventSequenceId);
        _tracker.HasPending.ShouldBeTrue();
    }

    async Task Store(int pending, bool enabled, bool atTheFloor)
    {
        var release = atTheFloor ? ClusterReleaseBoundary.ProjectionFutureParking : ClusterReleaseBoundary.ProjectionFutureReferences;
        var releases = Substitute.For<IClusterReleases>();
        releases.Summarize().Returns(new ClusterReleaseSummary([(release, 1)], 0, 0));
        _projectionFutures.AddFutureReference(Arg.Any<ProjectionFuture>(), Arg.Any<bool>()).Returns(pending);
        _step = new StoreFutures(_tracker, new ProjectionFuturesStore(_projectionFutures), _logger)
        {
            ClusterReleases = releases,
            Parking = new() { ParkingEnabled = enabled, PendingCap = Cap }
        };
        _context.AddDeferredFuture(CreateFuture());
        await _step.Perform(_projection, _context);
    }
}
