// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

/// <summary>
/// Another caller can make parked futures pending again, and nothing tells the pipeline.
/// </summary>
[PerFactSpecificationLifecycle]
public class when_a_future_is_readmitted_while_nothing_is_pending : given.futures_that_can_be_parked
{
    void Establish() => _resolveKey = _ => ChildOf("another-document");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_resolve_it_after_the_interval(bool isParkingEnabled)
    {
        _parking = ParkingWith(isParkingEnabled);
        CreateStep();
        await Handle(_parentEventType);
        _tracker.HasPending.ShouldBeFalse();
        AddWaiting(1, TimeSpan.Zero);

        _clock.Advance(_reprobeInterval - TimeSpan.FromSeconds(1));
        await Handle(_parentEventType);
        _waiting.Count.ShouldEqual(1);

        _clock.Advance(TimeSpan.FromSeconds(1));
        await Handle(_parentEventType);
        _waiting.ShouldBeEmpty();
    }

    [Fact]
    public async Task should_read_the_futures_once_per_interval_while_there_are_none()
    {
        await Handle(_parentEventType);
        _clock.Advance(_reprobeInterval);

        await Handle(_parentEventType);
        await Handle(_parentEventType);

        await _projectionFutures.Received(2).GetFuturesWithReferencesIfChanged(Arg.Any<ProjectionFuturesStamp?>());
    }

    [Fact]
    public async Task should_not_read_the_futures_while_a_silo_cannot_park()
    {
        RunTheClusterAt(ClusterReleaseBoundary.ProjectionFutureReferences);
        await Handle(_parentEventType);
        _clock.Advance(_reprobeInterval);

        await Handle(_parentEventType);

        await _projectionFutures.Received(1).GetFuturesWithReferencesIfChanged(Arg.Any<ProjectionFuturesStamp?>());
    }

    [Fact]
    public async Task should_not_fail_the_event_when_the_futures_cannot_be_read()
    {
        await Handle(_parentEventType);
        _clock.Advance(_reprobeInterval);
        _projectionFutures.GetFuturesWithReferencesIfChanged(Arg.Any<ProjectionFuturesStamp?>()).Returns(Task.FromException<ProjectionFuturesSnapshot>(new TimeoutException()));
        _projectionFutures.GetFuturesWithReferences().Returns(Task.FromException<IEnumerable<ProjectionFuture>>(new TimeoutException()));

        await Handle(_parentEventType);

        _tracker.HasPending.ShouldBeFalse();
    }
}
