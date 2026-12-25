// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Changes;
using Cratis.Chronicle.Storage.InMemory.Sinks;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_retrying_an_event;

/// <summary>
/// The event changes two roots holding the joined child. The second of the two writes fails once.
/// </summary>
public class and_a_child_join_parent_write_failed : for_ProjectionFactory.when_creating.given.a_projection_with_every_event_mappings_and_children
{
    const int LastWrite = 2;
    readonly TypeFormats _formats = new();
    InMemorySink _stored;
    ISink _sink;
    int _writes;
    Exception _failure;
    long _parentCountsAfterFailure;

    void Establish()
    {
        _definition = _definition.WithChild("notes", notes => notes
            .WithoutFrom()
            .WithJoin(_noteUpdated, new("id", new Dictionary<PropertyPath, string>(), "noteId")));
        _stored = new InMemorySink(_readModel, _formats);
        StoreParent("parent-a");
        StoreParent("parent-b");

        ISink stored = _stored;
        _sink = Substitute.For<ISink>();
        _sink.FindOrDefault(Arg.Any<Key>()).Returns(call => stored.FindOrDefault(call.Arg<Key>()));
        _sink.FindKeysHoldingChild(Arg.Any<ChildRemovedFromAll>()).Returns(call => stored.FindKeysHoldingChild(call.Arg<ChildRemovedFromAll>()));
        _sink.ApplyChangesWithResult(Arg.Any<Key>(), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), Arg.Any<EventSequenceNumber>(), Arg.Any<SinkWriteMode>())
            .Returns(call => ++_writes == LastWrite
                ? Task.FromException<SinkWriteResult>(new IOException("The parent write failed"))
                : stored.ApplyChangesWithResult(call.ArgAt<Key>(0), call.ArgAt<IChangeset<AppendedEvent, ExpandoObject>>(1), call.ArgAt<EventSequenceNumber>(2), call.ArgAt<SinkWriteMode>(3)));
    }

    async Task Because()
    {
        using var projection = (Projection)await _factory.Create(_eventStore, _namespace, _definition, _readModel, []);
        _failure = await Catch.Exception(() => Deliver(projection));
        _parentCountsAfterFailure = Count("parent-a") + Count("parent-b");
        await Deliver(projection);
    }

    void Destroy() => _stored.Dispose();

    [Fact] void should_fail_the_first_delivery() => _failure.ShouldBeOfExactType<IOException>();
    [Fact] void should_have_saved_one_parent_in_the_first_delivery() => _parentCountsAfterFailure.ShouldEqual(1L);
    [Fact] void should_count_the_event_once_on_each_parent() => (Count("parent-a"), Count("parent-b")).ShouldEqual((1L, 1L));

    async Task Deliver(Projection projection)
    {
        var incoming = new AppendedEvent(
            EventContext.EmptyWithEventSourceId("child-stream") with { EventType = _noteUpdated, Occurred = _occurred, SequenceNumber = 2 },
            new { noteId = 42 }.AsExpandoObject());
        var context = ProjectionEventContext.Empty(new ObjectComparer(), projection.ForProjection(incoming)) with
        {
            OperationType = projection.GetOperationTypeFor(_noteUpdated),
            GenerationDelivery = projection.GenerationDelivery
        };
        context = await new ResolveKey(_eventSequenceStorage, _sink, _formats, NullLogger<ResolveKey>.Instance).Perform(projection, context);
        context = await new SetInitialState(_sink, NullLogger<SetInitialState>.Instance).Perform(projection, context);
        context = await new HandleEvent(_eventSequenceStorage, _sink, NullLogger<HandleEvent>.Instance).Perform(projection, context);
        await new SaveChanges(_sink, Substitute.For<IChangesetStorage>(), false, NullLogger<SaveChanges>.Instance).Perform(projection, context);
    }

    void StoreParent(string id) =>
        _stored.Collection[id] = new { id, count = 0L, notes = new[] { new { id = 42 } } }.AsExpandoObject();

    long Count(string id)
    {
        IDictionary<string, object?> parent = _stored.Collection[id];
        return (long)parent["count"]!;
    }
}
