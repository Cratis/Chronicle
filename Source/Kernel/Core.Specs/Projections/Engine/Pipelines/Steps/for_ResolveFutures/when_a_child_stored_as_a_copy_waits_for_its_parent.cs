// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

[PerFactSpecificationLifecycle]
public class when_a_child_stored_as_a_copy_waits_for_its_parent : given.deferred_child_events
{
    PropertyExpression _childKey = "id";

    protected override PropertyExpression ChildKey => _childKey;

    [Theory]
    [InlineData("number", true, "line-1")]
    [InlineData("number", false, "line-1")]
    [InlineData("line.code", true, "code-1")]
    [InlineData("id", true, "order-1")]
    [InlineData(WellKnownExpressions.EventSourceId, true, "root")]
    [InlineData(null, true, "root")]
    [InlineData(null, false, "root")]
    public async Task should_give_the_child_the_same_key_as_when_the_parent_came_first(string? declaredKey, bool eventCarriesTheIdentifyingProperty, string expectedKey)
    {
        _childKey = declaredKey ?? PropertyExpression.NotSet;

        var parentFirst = await KeysAfter(RootCreated(1), ChildAdded(2, eventCarriesTheIdentifyingProperty));
        var childFirst = await KeysAfter(ChildAdded(1, eventCarriesTheIdentifyingProperty), RootCreated(2));

        parentFirst.ShouldEqual(expectedKey);
        childFirst.ShouldEqual(parentFirst);
    }

    [Fact]
    public async Task should_find_the_same_child_for_a_later_update_and_removal()
    {
        _childKey = "number";
        var run = await CreateRun(ChildrenPath, new PartitionRebuildFutures());
        await Handle(run, ChildAdded(1, true));
        await Handle(run, RootCreated(2));

        var updated = await Handle(run, Event(_emailChanged, 3, new { id = "order-1", number = "line-1", email = "updated@example.com" }));
        var afterUpdate = await run.StoredChildren(updated.Key);
        var removed = await Handle(run, Event(_childRemoved, 4, new { id = "order-1", number = "line-1" }));
        var afterRemoval = await run.StoredChildren(removed.Key);

        afterUpdate.Select(child => $"{child["id"]}={child["name"]},{child["email"]}").ShouldContainOnly("line-1=Child,updated@example.com");
        afterRemoval.ShouldBeEmpty();
    }

    [Fact]
    public async Task should_add_the_child_once_when_two_equal_events_waited_for_it()
    {
        _childKey = "id";

        var keys = await KeysAfter(ChildAdded(1, true), ChildAdded(2, true), RootCreated(3));

        keys.ShouldEqual("order-1");
    }

    [Fact]
    public async Task should_remove_a_waiting_event_the_projection_no_longer_handles()
    {
        var waiting = new PartitionRebuildFutures();
        await Handle(await CreateRun(ChildrenPath, waiting), ChildAdded(1, true));
        var future = (await waiting.GetFutures()).Single();
        EventType noLongerHandled = "ChildImportedToRoot";
        var futures = new PartitionRebuildFutures();
        await futures.AddFuture(future with { Event = future.Event with { Context = future.Event.Context with { EventType = noLongerHandled } } });
        var run = await CreateRun(ChildrenPath, futures);

        var root = await Handle(run, RootCreated(2));

        (await futures.GetFutures()).ShouldBeEmpty();
        (await run.StoredChildren(root.Key)).ShouldBeEmpty();
    }

    async Task<string> KeysAfter(params AppendedEvent[] events)
    {
        var futures = new PartitionRebuildFutures();
        var run = await CreateRun(ChildrenPath, futures);
        ProjectionEventContext? context = null;
        foreach (var @event in events)
        {
            context = await Handle(run, @event);
        }

        (await futures.GetFutures()).ShouldBeEmpty();
        return string.Join(',', (await run.StoredChildren(context!.Key)).Select(child => child["id"]));
    }

    static async Task<ProjectionEventContext> Handle(DeferredChildRun run, AppendedEvent @event)
    {
        await Append(run, @event);
        return await run.Process(@event);
    }

    static AppendedEvent RootCreated(ulong sequence) => Event(_rootCreated, sequence, new { name = "Root" });

    static AppendedEvent ChildAdded(ulong sequence, bool carriesTheIdentifyingProperty) => carriesTheIdentifyingProperty
        ? Event(_childAdded, sequence, new { id = "order-1", number = "line-1", line = new { code = "code-1" }, name = "Child", email = "initial@example.com" })
        : Event(_childAdded, sequence, new { number = "line-1", line = new { code = "code-1" }, name = "Child", email = "initial@example.com" });
}
