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

public class when_the_child_key_is_another_property_than_the_one_identifying_the_child : given.deferred_child_events
{
    readonly FuturesTelemetry _telemetry = new();
    readonly IClusterReleases _releases = Substitute.For<IClusterReleases>();
    readonly IEventGenerationRelease _release = Substitute.For<IEventGenerationRelease>();
    readonly AppendedEvent _root = Event(_rootCreated, 2, new { name = "Root" });

    protected override PropertyExpression ChildKey => "number";

    void Establish()
    {
        _releases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.ProjectionFutureReferences, 1)], 0, 0));
        _release.Release(Arg.Any<EventStoreName>(), Arg.Any<IEnumerable<EventType>>(), Arg.Any<IDictionary<EventType, EventTypeSchema>>(), Arg.Any<IEnumerable<AppendedEvent>>())
            .Returns(call => call.Arg<IEnumerable<AppendedEvent>>().ToArray());
    }

    void Destroy() => _telemetry.Dispose();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_give_the_child_the_same_key_as_when_the_parent_came_first(bool eventCarriesTheIdentifyingProperty)
    {
        var child = eventCarriesTheIdentifyingProperty
            ? Event(_childAdded, 1, new { id = "order-1", number = "line-1", name = "Child", email = "child@example.com" })
            : Event(_childAdded, 1, new { number = "line-1", name = "Child", email = "child@example.com" });

        var parentFirst = await Run("parent-first", _root, child with { Context = child.Context with { SequenceNumber = 3 } });
        var childFirst = await Run("child-first", child, _root);

        parentFirst.ShouldEqual("line-1=Child");
        childFirst.ShouldEqual(parentFirst);
    }

    async Task<string> Run(string name, params AppendedEvent[] events)
    {
        var (grain, _) = await a_persisted_futures_store.CreateStore(_telemetry, new ProjectionFuturesKey($"projection-{name}", "store", "namespace"), releases: _releases);
        var run = await CreateRun(ChildrenPath, new ProjectionFuturesStore(grain), _releases, _release);
        ProjectionEventContext? context = null;
        foreach (var @event in events)
        {
            await Append(run, @event);
            context = await run.Process(@event);
            if (@event.Context.SequenceNumber == 1UL)
            {
                (await grain.GetFuturesWithReferences()).Single().IsReference.ShouldBeTrue();
            }
        }

        (await grain.GetFuturesWithReferences()).ShouldBeEmpty();
        return string.Join(',', (await run.StoredChildren(context!.Key)).Select(child => $"{child["id"]}={child["name"]}"));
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
}
