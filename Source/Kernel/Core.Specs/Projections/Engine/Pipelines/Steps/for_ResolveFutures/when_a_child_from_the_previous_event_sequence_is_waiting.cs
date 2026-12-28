// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections.for_ProjectionFutures.given;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

/// <summary>
/// The projection has moved to another event sequence, where the sequence number of a waiting child is another event.
/// </summary>
public class when_a_child_from_the_previous_event_sequence_is_waiting : given.deferred_child_events
{
    readonly FuturesTelemetry _telemetry = new();
    readonly IEventGenerationRelease _release = Substitute.For<IEventGenerationRelease>();

    void Establish() =>
        _release.Release(Arg.Any<EventStoreName>(), Arg.Any<IEnumerable<EventType>>(), Arg.Any<IDictionary<EventType, EventTypeSchema>>(), Arg.Any<IEnumerable<AppendedEvent>>())
            .Returns(call => call.Arg<IEnumerable<AppendedEvent>>().ToArray());

    void Destroy() => _telemetry.Dispose();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_add_the_new_child_when_its_parent_arrives(bool useReferences)
    {
        var releases = Substitute.For<IClusterReleases>();
        releases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.ProjectionFutureReferences, 1)], useReferences ? 0 : 1, 0));
        var (grain, _) = await a_persisted_futures_store.CreateStore(_telemetry, FuturesTelemetry.Key, releases: releases);
        var store = new ProjectionFuturesStore(grain);
        await store.AddFuture(await DeferredFromThePreviousSequence());

        var run = await CreateRun(ChildrenPath, store, releases, useReferences ? _release : null);
        var child = Child("root", "new-child");
        await Append(run, child);
        await run.Process(child);
        var context = await run.Process(Event(_rootCreated, 2, new { name = "Root" }));

        (await run.StoredChildren(context.Key)).Select(stored => stored["id"]).ShouldContainOnly("new-child");
        (await store.GetFutures()).ShouldBeEmpty();
    }

    static AppendedEvent Child(EventSourceId parent, string id)
    {
        var child = Event(_childAdded, 1, new { id, name = "Child", email = "child@example.com" });
        return child with { Context = child.Context with { EventSourceId = parent } };
    }

    static async Task Append(DeferredChildRun run, AppendedEvent @event)
    {
        var context = @event.Context;
        var result = await run.EventLog.AppendMany(
        [
            new EventToAppendToStorage(context.SequenceNumber, EventSourceType.Default, context.EventSourceId, EventStreamType.All, EventStreamId.Default, context.EventType, CorrelationId.New(), [], [], [], DateTimeOffset.UnixEpoch, @event.Content, EventHash.NotSet)
        ]);
        result.TryGetResult(out _).ShouldBeTrue();
    }

    async Task<ProjectionFuture> DeferredFromThePreviousSequence()
    {
        var futures = new PartitionRebuildFutures();
        var run = await CreateRun(ChildrenPath, futures);
        await run.Process(Child("previous-root", "previous-child"));

        // This form is stored without its event sequence, so it is not known after the grain is loaded again.
        return (await futures.GetFutures()).Single() with { EventSequenceId = null };
    }
}
