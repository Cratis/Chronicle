// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Projections.Engine.Pipelines;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage.Changes;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_receiving_events;

[PerFactSpecificationLifecycle]
public class and_retrying_a_replay_with_pinned_generation : given.a_pinned_subscriber
{
    const int PendingCap = 1;

    IProjectionFutures _futures;

    void Establish()
    {
        _projection.EventSequenceId.Returns(_key.EventSequenceId);
        _futures = Substitute.For<IProjectionFutures>();
        _futures.AddFutureReference(Arg.Any<ProjectionFuture>(), pinned: true).Returns(PendingCap + 1);
        var releases = Substitute.For<IClusterReleases>();
        releases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.ProjectionFutureParking, 1)], 0, 0));
        var store = new StoreFutures(_futures, new ProjectionFuturesTracker(), NullLogger<StoreFutures>.Instance)
        {
            ClusterReleases = releases,
            Parking = new() { ParkingEnabled = true, PendingCap = PendingCap }
        };
        var pipeline = new ProjectionPipeline(
            _projection,
            Substitute.For<ISink>(),
            Substitute.For<IChangesetStorage>(),
            Substitute.For<IObjectComparer>(),
            [new DeferChild(), store],
            new ProjectionHandleLock(),
            Substitute.For<IReplayScopedCache>(),
            NullLogger<ProjectionPipeline>.Instance,
            () => Task.CompletedTask);
        var binding = new ProjectionPipelineBinding(_projection, pipeline);
        _pipelines.TryGetCurrent(_key.EventStore, _key.Namespace, _projection.Identifier, out Arg.Any<ProjectionPipelineBinding?>())
            .Returns(call =>
            {
                call[3] = binding;
                return true;
            });
    }

    [Theory]
    [InlineData(ObservationOrigin.Unknown, false)]
    [InlineData(ObservationOrigin.Retry, true)]
    public async Task should_store_the_deferred_event_as_replayed_without_parking_older_futures(ObservationOrigin origin, bool asPage)
    {
        var retry = new ObserverSubscriberContext(null) { Origin = origin, ReplayEpoch = new ReplayEpoch(Guid.NewGuid()) };
        var result = asPage
            ? await _subscriber.OnNextPage([_event], retry)
            : await _subscriber.OnNext("the-partition", [_event], retry);

        result.State.ShouldEqual(ObserverSubscriberState.Ok);
        await _futures.Received(1).AddFutureReference(
            Arg.Is<ProjectionFuture>(future =>
                future.Event.Context.SequenceNumber == _event.Context.SequenceNumber &&
                future.Event.Context.EventType == _pin &&
                future.Event.Context.ObservationState.HasFlag(EventObservationState.Replay)),
            pinned: true);
        await _futures.DidNotReceive().EnforcePendingCap(_key.EventSequenceId);
    }

    sealed class DeferChild : ICanPerformProjectionPipelineStep
    {
        public ValueTask<ProjectionEventContext> Perform(Engine.IProjection projection, ProjectionEventContext context)
        {
            context.AddDeferredFuture(new ProjectionFuture(
                ProjectionFutureId.New(),
                projection.Identifier,
                context.Event,
                PropertyPath.Root,
                new PropertyPath("children"),
                PropertyPath.NotSet,
                PropertyPath.NotSet,
                new Key("parent", ArrayIndexers.NoIndexers),
                DateTimeOffset.UtcNow));
            return ValueTask.FromResult(context);
        }
    }
}
