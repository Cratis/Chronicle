// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Changes;
using Cratis.Chronicle.Storage.InMemory.Sinks;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating;

public class and_an_included_accumulator_handles_a_child_join_matching_several_parents : given.a_projection_with_every_event_mappings_and_children
{
    readonly TypeFormats _formats = new();
    InMemorySink _sink;

    void Establish()
    {
        _definition = _definition.WithChild("notes", notes => notes
            .WithoutFrom()
            .WithJoin(_noteUpdated, new("id", new Dictionary<PropertyPath, string>(), "noteId")));
        _sink = new InMemorySink(_readModel, _formats);
        StoreParent("parent-a", 5L);
        StoreParent("parent-b", 10L);
        StoreParent("different-child", 20L, 65);
    }

    void Destroy() => _sink.Dispose();

    [Theory]
    [InlineData(42, 6L, 11L)]
    [InlineData(99, 5L, 10L)]
    public async Task should_increment_only_matching_parents_once(int noteId, long countA, long countB)
    {
        using var projection = (Projection)await _factory.Create(_eventStore, _namespace, _definition, _readModel, []);
        var incoming = new AppendedEvent(
            EventContext.EmptyWithEventSourceId("child-stream") with { EventType = _noteUpdated, Occurred = _occurred, SequenceNumber = 2 },
            new { noteId }.AsExpandoObject());
        var context = ProjectionEventContext.Empty(new ObjectComparer(), projection.ForProjection(incoming)) with
        {
            OperationType = projection.GetOperationTypeFor(_noteUpdated),
            GenerationDelivery = projection.GenerationDelivery
        };
        context = await new ResolveKey(_eventSequenceStorage, _sink, _formats, NullLogger<ResolveKey>.Instance).Perform(projection, context);
        context = await new SetInitialState(_sink, NullLogger<SetInitialState>.Instance).Perform(projection, context);
        context = await new HandleEvent(_eventSequenceStorage, _sink, NullLogger<HandleEvent>.Instance).Perform(projection, context);
        context = await new SaveChanges(_sink, Substitute.For<IChangesetStorage>(), false, NullLogger<SaveChanges>.Instance).Perform(projection, context);

        context.FailedPartitions.ShouldBeEmpty();
        (Count("parent-a"), Count("parent-b"), Count("different-child")).ShouldEqual((countA, countB, 20L));
        _sink.Collection.Count.ShouldEqual(3);
    }

    void StoreParent(string id, long count, int noteId = 42) =>
        _sink.Collection[id] = new { id, count, notes = new[] { new { id = noteId }, new { id = noteId } } }.AsExpandoObject();

    long Count(string id)
    {
        IDictionary<string, object?> parent = _sink.Collection[id];
        return (long)parent["count"]!;
    }
}
