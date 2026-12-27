// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

/// <summary>
/// A copy loaded from storage does not say which event sequence it came from. The event at its sequence number decides whether it can be applied.
/// </summary>
[PerFactSpecificationLifecycle]
public class when_a_copy_without_a_known_event_sequence_is_waiting : given.deferred_child_events
{
    [Fact]
    public Task should_add_the_child_once_when_the_sequence_holds_its_event() => ShouldBeAddedOnce(Child("root"));

    [Fact]
    public Task should_add_the_child_once_when_the_sequence_holds_its_event_in_another_generation() =>
        ShouldBeAddedOnce(OfType(Child("root"), new EventType(_childAdded.Id, 2)));

    [Fact]
    public Task should_keep_waiting_when_the_sequence_holds_an_event_of_another_type() => ShouldKeepWaiting(OfType(Child("root"), _emailChanged));

    [Fact]
    public Task should_keep_waiting_when_the_sequence_holds_an_event_of_another_event_source() => ShouldKeepWaiting(Child("another-root"));

    [Fact]
    public Task should_keep_waiting_when_the_sequence_holds_no_event() => ShouldKeepWaiting(null);

    [Fact]
    public async Task should_remove_the_copy_when_its_event_is_redacted()
    {
        var (added, waiting) = await ParentArrives(Child("root"), redacted: true);

        added.ShouldBeEmpty();
        waiting.ShouldEqual(0);
    }

    [Fact]
    public Task should_keep_waiting_when_the_redacted_event_is_of_another_type() => ShouldKeepWaiting(OfType(Child("root"), _emailChanged), redacted: true);

    [Fact]
    public Task should_keep_waiting_when_the_redacted_event_is_of_another_event_source() => ShouldKeepWaiting(Child("another-root"), redacted: true);

    static AppendedEvent Child(EventSourceId parent)
    {
        var child = Event(_childAdded, 1, new { id = "child", name = "Child", email = "child@example.com" });
        return child with { Context = child.Context with { EventSourceId = parent } };
    }

    static AppendedEvent OfType(AppendedEvent @event, EventType type) => @event with { Context = @event.Context with { EventType = type } };

    async Task ShouldBeAddedOnce(AppendedEvent stored)
    {
        var (added, waiting) = await ParentArrives(stored);

        added.ShouldContainOnly("child");
        waiting.ShouldEqual(0);
    }

    async Task ShouldKeepWaiting(AppendedEvent? stored, bool redacted = false)
    {
        var (added, waiting) = await ParentArrives(stored, redacted);

        added.ShouldBeEmpty();
        waiting.ShouldEqual(1);
    }

    async Task<(object?[] Added, int Waiting)> ParentArrives(AppendedEvent? stored, bool redacted = false)
    {
        var deferred = new PartitionRebuildFutures();
        await (await CreateRun(ChildrenPath, deferred)).Process(Child("root"));
        var futures = new PartitionRebuildFutures();
        await futures.AddFuture((await deferred.GetFutures()).Single() with { EventSequenceId = null });

        var run = await CreateRun(ChildrenPath, futures);
        if (stored is not null)
        {
            await Append(run, stored);
        }

        if (redacted)
        {
            await run.EventLog.Redact(1, "Requested", CorrelationId.New(), [], [], DateTimeOffset.UnixEpoch);
        }

        await run.Process(Event(_rootCreated, 2, new { name = "Root" }));
        var context = await run.Process(Event(_rootCreated, 3, new { name = "Root" }));
        var added = (await run.StoredChildren(context.Key)).Select(child => child["id"]).ToArray();
        return (added, (await futures.GetFutures()).Count());
    }
}
