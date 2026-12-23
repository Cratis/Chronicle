// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Projections.for_ProjectionFutures.given;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

public class when_comparing_a_resolved_reference_with_a_replay : given.deferred_child_events
{
    readonly FuturesTelemetry _telemetry = new();
    readonly IClusterReleases _releases = Substitute.For<IClusterReleases>();
    readonly IEventGenerationRelease _release = Substitute.For<IEventGenerationRelease>();
    readonly AppendedEvent _root = Event(_rootCreated, 2, new { name = "Root" });
    string? _erased;

    void Establish()
    {
        _releases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.ProjectionFutureReferences, 1)], 0, 0));
        _release.Release(Arg.Any<EventStoreName>(), Arg.Any<IEnumerable<EventType>>(), Arg.Any<IDictionary<EventType, EventTypeSchema>>(), Arg.Any<IEnumerable<AppendedEvent>>())
            .Returns(call => call.Arg<IEnumerable<AppendedEvent>>().Select(stored => stored.Context.EventType == _childAdded ? ReleasedChild() : stored).ToArray());
    }

    void Destroy() => _telemetry.Dispose();

    [Theory]
    [InlineData(null, "child-1=Child")]
    [InlineData("name", "child-1=")]
    [InlineData("id", "")]
    public async Task should_end_in_the_same_read_model(string? erasedAfterDeferral, string expected)
    {
        // The value is erased between the child and its parent in the live run, and before the replay starts.
        var live = await Run("live", () => _erased = erasedAfterDeferral);
        var replayed = await Run("replay", () => { });

        live.ShouldEqual(expected);
        replayed.ShouldEqual(live);
    }

    async Task<string> Run(string name, Action beforeRoot)
    {
        var (grain, _) = await a_persisted_futures_store.CreateStore(_telemetry, new ProjectionFuturesKey($"projection-{name}", "store", "namespace"), releases: _releases);
        var run = await CreateRun(ChildrenPath, new ProjectionFuturesStore(grain), _releases, _release);
        await Append(run, ReleasedChild());
        await run.Process(ReleasedChild());
        (await grain.GetFuturesWithReferences()).Single().IsReference.ShouldBeTrue();

        beforeRoot();
        await Append(run, _root);
        var context = await run.Process(_root);

        (await grain.GetFuturesWithReferences()).ShouldBeEmpty();
        return string.Join(',', (await run.StoredChildren(context.Key)).Select(child => $"{child["id"]}={child["name"]}"));
    }

    AppendedEvent ReleasedChild() => Event(_childAdded, 1, new
    {
        id = _erased == "id" ? string.Empty : "child-1",
        name = _erased == "name" ? string.Empty : "Child",
        email = "child@example.com"
    }) with { ErasedProperties = _erased is null ? [] : [_erased] };

    static async Task Append(DeferredChildRun run, AppendedEvent @event)
    {
        var context = @event.Context;
        var result = await run.EventLog.AppendMany(
        [
            new EventToAppendToStorage(context.SequenceNumber, EventSourceType.Default, context.EventSourceId, EventStreamType.All, EventStreamId.Default, context.EventType, CorrelationId.New(), [], [], [], DateTimeOffset.UnixEpoch, @event.Content, EventHash.NotSet)
        ]);
        result.TryGetResult(out _).ShouldBeTrue();
    }
}
