// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

public class when_the_child_key_of_a_stored_copy_cannot_be_read : given.a_resolve_futures_step
{
    static readonly EventType _unreadable = new("UnreadableChildAdded", EventTypeGeneration.First);
    ProjectionFuture _waiting;
    ProjectionFuture _sibling;
    IProjection _child;
    List<ProjectionFuture> _stored;

    void Establish()
    {
        _child = Substitute.For<IProjection>().ReleasingEventsAsStored().ResolvingChildKeysFrom("id");
        _child.Parent.Returns(_projection);
        _child.Path.Returns(new ProjectionPath("children"));
        _child.ChildrenPropertyPath.Returns(new PropertyPath("children"));
        _child.GetKeyResolverFor(_unreadable).Returns((_, _, _) => Task.FromResult<KeyResolverResult>(KeyResolverResult.Unresolvable()));
        _child.OnNext(Arg.Do<ProjectionEventContext>(context =>
            context.Changeset.AddChild<ExpandoObject>(new PropertyPath("children"), new PropertyPath("id"), "child-key", [], context.Key.ArrayIndexers)));
        _projection.ChildProjections.Returns([_child]);

        _waiting = Future(AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(_unreadable, 1));
        _sibling = Future(AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(_event.Context.EventType, 2));
        _stored = [_waiting, _sibling];
        _projectionFutures.GetFuturesWithReferences().Returns(_ => Task.FromResult<IEnumerable<ProjectionFuture>>([.. _stored]));

        // A future that resolves without changes is only removed here. A store that kept it would be read forever.
        _projectionFutures.ResolveFuture(Arg.Any<ProjectionFutureId>()).Returns(call =>
        {
            _stored.RemoveAll(future => future.Id == call.Arg<ProjectionFutureId>());
            return Task.CompletedTask;
        });
        _tracker.HasPending = true;

        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)[WellKnownProperties.ReadModelInstanceInitialized] = true;
        _context = _context with
        {
            Key = _waiting.ParentKey,
            Changeset = new Changeset<AppendedEvent, ExpandoObject>(new ObjectComparer(), _event, state)
        };
    }

    async Task Because()
    {
        await _step.Perform(_projection, _context);
        await _step.Perform(_projection, _context);
        await _step.Perform(_projection, _context);
    }

    [Fact] void should_not_project_the_event_under_a_guessed_key() => _child.DidNotReceive().OnNext(Arg.Is<ProjectionEventContext>(context => context.Event.Context.EventType == _unreadable));
    [Fact] void should_keep_the_future() => _projectionFutures.DidNotReceive().ResolveFuture(_waiting.Id);
    [Fact] void should_still_resolve_its_sibling() => _context.PendingFutureSaves.Select(save => save.FutureId).Distinct().ShouldContainOnly(_sibling.Id);
    [Fact] void should_warn_only_once() => _logger.Count(LogLevel.Warning, nameof(MissingRoutingInputsForProjectionFuture)).ShouldEqual(1);
    [Fact] void should_report_later_attempts_at_debug() => _logger.Count(LogLevel.Debug, nameof(MissingRoutingInputsForProjectionFuture)).ShouldBeGreaterThan(0);

    ProjectionFuture Future(AppendedEvent @event) => new(
        ProjectionFutureId.New(),
        _projection.Identifier,
        @event,
        PropertyPath.Root,
        new PropertyPath("children"),
        new PropertyPath("id"),
        new PropertyPath("id"),
        new Key("parent-key", ArrayIndexers.NoIndexers),
        DateTimeOffset.UtcNow)
    { EventSequenceId = EventSequenceId.Log };
}
