// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures.when_processing_events_live;

/// <summary>
/// A root's event types include the events of every one of its children, so "this event can create the parent" has to be
/// asked of the root's own event types. Asked of all of them, every event the projection handles - a plain child event
/// included - re-resolved every child still waiting for its parent, each re-resolution reading the event sequence. A read
/// model whose children wait for parents that never come (a stream with no registering event) then paid for all of them,
/// again, on every event it handled.
/// </summary>
public class and_many_children_wait_for_a_parent_while_a_child_event_is_handled : Specification
{
    const int WaitingChildren = 200;

    static readonly EventType _parentType = new("parent-created", 1);
    static readonly EventType _childType = new("child-added", 1);

    ResolveFutures _step;
    IProjection _projection;
    IProjection _child;
    ProjectionFuturesTracker _tracker;
    int _resolverCalls;

    void Establish()
    {
        _projection = Substitute.For<IProjection>().ReleasingEventsAsStored();
        _projection.Identifier.Returns(new ProjectionId("activity"));
        _projection.TargetReadModelSchema.Returns(new JsonSchema());
        _projection.ChildrenPropertyPath.Returns(PropertyPath.Root);
        _projection.EventTypes.Returns([_parentType, _childType]);
        _projection.OwnEventTypes.Returns([_parentType]);

        _child = Substitute.For<IProjection>().ReleasingEventsAsStored();
        _child.Parent.Returns(_projection);
        _child.Path.Returns(new ProjectionPath("children"));
        _child.ChildrenPropertyPath.Returns(new PropertyPath("children"));
        _child.GetKeyResolverFor(_childType).Returns((_, _, _) =>
        {
            Interlocked.Increment(ref _resolverCalls);
            return Task.FromResult<KeyResolverResult>(KeyResolverResult.Unresolvable());
        });
        _projection.ChildProjections.Returns([_child]);

        var futures = Enumerable.Range(0, WaitingChildren).Select(index => new ProjectionFuture(
            ProjectionFutureId.New(),
            _projection.Identifier,
            AppendedEvent.EmptyWithEventType(_childType),
            PropertyPath.Root,
            new PropertyPath("children"),
            new PropertyPath("id"),
            new PropertyPath("id"),
            new Key($"no-parent-{index}", ArrayIndexers.NoIndexers),
            DateTimeOffset.UtcNow)
        { EventSequenceId = EventSequenceId.Log }).ToArray();

        var store = Substitute.For<IProjectionFutures>();
        store.GetFuturesWithReferences().Returns(Task.FromResult<IEnumerable<ProjectionFuture>>(futures));
        store.ServeFuturesFromTheFullList();
        _tracker = new ProjectionFuturesTracker { HasPending = true };
        _step = new ResolveFutures(
            _tracker,
            new ProjectionFuturesStore(store),
            Substitute.For<ITypeFormats>(),
            new ObjectComparer(),
            Substitute.For<ICanProtectFutureChangesets>(),
            NullLogger<ResolveFutures>.Instance,
            Substitute.For<IEventSequenceStorage>(),
            Substitute.For<ISink>());
    }

    async Task Because()
    {
        var childEvent = AppendedEvent.EmptyWithEventType(_childType);
        var changeset = new Changeset<AppendedEvent, ExpandoObject>(new ObjectComparer(), childEvent, new ExpandoObject());
        await _step.Perform(_projection, new ProjectionEventContext(
            new Key("root", ArrayIndexers.NoIndexers),
            childEvent,
            changeset,
            ProjectionOperationType.None,
            NeedsInitialState: false));
    }

    [Fact] void should_not_resolve_any_waiting_child_again() => _resolverCalls.ShouldEqual(0);
    [Fact] void should_keep_waiting() => _tracker.HasPending.ShouldBeTrue();
}
