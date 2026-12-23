// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage.EventSequences;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

public class when_a_released_future_has_erased_values : given.a_resolve_futures_step_over_a_real_grain
{
    [Theory]
    [InlineData("parentId", "")]
    [InlineData("parentId", 0)]
    [InlineData("childId", "")]
    [InlineData("note", "")]
    public async Task should_only_apply_the_future_if_its_routing_inputs_are_intact(string erasedProperty, object erasedValue)
    {
        var original = FutureAt(8);
        var reference = ProjectionFutureReference.From(original, Concepts.EventSequences.EventSequenceId.Log);
        var released = original.Event with
        {
            Content = new
            {
                parentId = erasedProperty == "parentId" ? erasedValue : "parent-key",
                childId = erasedProperty == "childId" ? erasedValue : "child-key",
                note = erasedProperty == "note" ? erasedValue : "fictional-private-child-note"
            }.AsExpandoObject(),
            ErasedProperties = [erasedProperty]
        };
        // In the parent case, the current read model is deliberately addressable by the erased value.
        if (erasedProperty == "parentId")
        {
            _context = _context with { Key = new Key(erasedValue, ArrayIndexers.NoIndexers) };
        }

        // A child whose identifier was erased is already there and belongs to somebody else.
        var other = new { id = erasedValue, note = "somebody-else" }.AsExpandoObject();
        ((IDictionary<string, object?>)_context.Changeset.CurrentState)["children"] = new List<object> { other };

        var releases = Substitute.For<IClusterReleases>();
        releases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.ProjectionFutureReferences, 1)], 0, 0));
        var removed = false;
        _projectionFutures = Substitute.For<IProjectionFutures>();
        _projectionFutures.GetFuturesIfChanged(Arg.Any<ProjectionFuturesStamp?>()).Returns(_ => new ProjectionFuturesSnapshot(
            new ProjectionFuturesStamp(Guid.Empty, removed ? 2 : 1), removed ? [] : [reference], removed ? 0 : 1));
        _projectionFutures.ResolveFuture(reference.Id).Returns(_ =>
        {
            removed = true;
            return Task.CompletedTask;
        });
        _step = new ResolveFutures(_tracker, new ProjectionFuturesStore(_projectionFutures), _typeFormats, _objectComparer, _futureProtection, _logger, _eventSequenceStorage, _sink)
        {
            ClusterReleases = releases
        };
        _projection.GenerationDelivery.Returns(EventGenerationDelivery.Pinned);
        _projection.ReleaseEvent(reference.Event.Context.EventType, original.Event).Returns(released);
        _child.HasParent.Returns(true);
        _child.ChildProjections.Returns([]);
        _child.EventTypes.Returns([released.Context.EventType]);
        _projection.OwnEventTypes.Returns([_context.Event.Context.EventType]);
        var resolver = new KeyResolvers(NullLogger<KeyResolvers>.Instance);
        _child.GetKeyResolverFor(released.Context.EventType).Returns(resolver.FromParentHierarchy(
            _child,
            resolver.FromEventValueProvider(EventValueProviders.EventContent("childId")),
            resolver.FromEventValueProvider(EventValueProviders.EventContent("parentId")),
            reference.IdentifiedByProperty));
        var cursor = Substitute.For<IEventCursor>();
        cursor.MoveNext().Returns(true, false);
        cursor.Current.Returns([original.Event]);
        _eventSequenceStorage.GetRange(8, 8).Returns(cursor);
        object? observedNote = null;
        _onChildNext = context => observedNote = ((IDictionary<string, object?>)context.Event.Content)["note"];

        await _step.Perform(_projection, _context);

        removed.ShouldBeTrue();
        observedNote.ShouldEqual(erasedProperty == "note" ? erasedValue : null);
        ((IDictionary<string, object?>)other)["note"].ShouldEqual("somebody-else");
        _child.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(IProjection.OnNext)).ShouldEqual(erasedProperty == "note" ? 1 : 0);
        _context.PendingFutureSaves.ShouldBeEmpty();
    }
}
