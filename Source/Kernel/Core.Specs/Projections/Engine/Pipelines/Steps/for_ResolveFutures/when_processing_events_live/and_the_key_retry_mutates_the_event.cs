// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures.when_processing_events_live;

public class and_the_key_retry_mutates_the_event : Cratis.Chronicle.Projections.Engine.for_KeyResolvers.given.a_parent_key_history
{
    const string Mutation = "mutatedByResolver";
    ResolveFutures _step;
    ProjectionFuturesTracker _tracker;
    ProjectionFuture _future;
    AppendedEvent _parentEvent;
    ProjectionEventContext _result;
    ProjectionEventContext? _applied;

    async Task Establish()
    {
        _parent.ChildrenPropertyPath.Returns(PropertyPath.Root);
        _parent.ChildProjections.Returns([_child]);
        _parent.TargetReadModelSchema.Returns(new JsonSchema());
        var deferred = (DeferredKey)await _resolveChild(_storage, _sink, await AppendChild());
        _future = deferred.Future;
        _future = _future with
        {
            Event = _future.Event with
            {
                Context = _future.Event.Context with
                {
                    Causation = [new Causation(DateTimeOffset.UtcNow, "Test", new Dictionary<string, string> { ["origin"] = "original" })]
                }
            }
        };
        _child.GetKeyResolverFor(_childEventType).Returns(async (storage, sink, @event) =>
        {
            ((IDictionary<string, object?>)@event.Content)[Mutation] = true;
            @event.Context.Causation.First().Properties["origin"] = Mutation;
            return await _resolveChild(storage, sink, @event);
        });
        _child.OnNext(Arg.Do<ProjectionEventContext>(context =>
        {
            _applied = context;
            context.Event.Context.Causation.First().Properties["applied"] = Mutation;
            context.Changeset.AddChild<ExpandoObject>(
                new PropertyPath("children"),
                new PropertyPath("id"),
                context.Key.ArrayIndexers.All.Single().Identifier,
                [],
                context.Key.ArrayIndexers);
        }));
        await Append(1, _parentEventType, ParentSource, new { rootId = OriginalRoot });
        _parentEvent = await _storage.GetEventAt(1);

        var futures = Substitute.For<IProjectionFutures>();
        futures.GetFuturesWithReferences().Returns(Task.FromResult<IEnumerable<ProjectionFuture>>([_future]));
        futures.ServeFuturesFromTheFullList();
        _tracker = new ProjectionFuturesTracker { HasPending = true };
        _step = new ResolveFutures(_tracker, new ProjectionFuturesStore(futures), Substitute.For<ITypeFormats>(), new ObjectComparer(), Substitute.For<ICanProtectFutureChangesets>(), NullLogger<ResolveFutures>.Instance, _storage, _sink);
    }

    async Task Because() => _result = await _step.Perform(_parent, ContextFor(OriginalRoot));

    async Task<AppendedEvent> AppendChild()
    {
        await Append(0, _childEventType, ChildSource, new { parentId = ParentSource });
        return await _storage.GetEventAt(0);
    }

    ProjectionEventContext ContextFor(string key)
    {
        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)[WellKnownProperties.ReadModelInstanceInitialized] = true;
        var changeset = new Changeset<AppendedEvent, ExpandoObject>(new ObjectComparer(), _parentEvent, state);
        var context = new ProjectionEventContext(new Key(key, ArrayIndexers.NoIndexers), _parentEvent, changeset, ProjectionOperationType.None, NeedsInitialState: false);
        context.MemoizeResolvedKey(_resolveChild, KeyResolverResult.Resolved(new Key(OriginalRoot, ArrayIndexers.NoIndexers)));
        return context;
    }

    [Fact] void should_release_the_child() => _result.PendingFutureSaves.Single().FutureId.ShouldEqual(_future.Id);
    [Fact] void should_not_hand_the_resolvers_changes_to_projection_code() => ((IDictionary<string, object?>)_applied!.Event.Content).ContainsKey(Mutation).ShouldBeFalse();
    [Fact] void should_keep_the_cached_event_unchanged() => ((IDictionary<string, object?>)_tracker.Futures.Single().Event.Content).ContainsKey(Mutation).ShouldBeFalse();
    [Fact] void should_keep_the_cached_causation_unchanged() => _tracker.Futures.Single().Event.Context.Causation.First().Properties.ShouldEqual(new Dictionary<string, string> { ["origin"] = "original" });
}
