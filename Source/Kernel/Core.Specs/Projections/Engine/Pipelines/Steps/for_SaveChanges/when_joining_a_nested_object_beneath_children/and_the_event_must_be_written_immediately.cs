// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Changes;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_joining_a_nested_object_beneath_children;

public class and_the_event_must_be_written_immediately : given.a_nested_join_beneath_children
{
    ISink _writingSink;

    void Establish()
    {
        StoreDepartment("dept-a", Employee("e1", "c1"));
        _writingSink = Substitute.For<ISink>();
        _writingSink.FindKeysHoldingChild(Arg.Any<ChildRemovedFromAll>()).Returns(call => _sink.FindKeysHoldingChild(call.Arg<ChildRemovedFromAll>()));
        _writingSink.FindOrDefault(Arg.Any<Key>()).Returns(call => _sink.FindOrDefault(call.Arg<Key>()));
        _writingSink.ApplyChangesImmediatelyWithResult(Arg.Any<Key>(), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), Arg.Any<EventSequenceNumber>(), Arg.Any<SinkWriteMode>())
            .Returns(SinkWriteResult.Applied([]));
    }

    async Task Because()
    {
        var @event = CompanyRenamed("c1", "Acme", 10);
        var context = ProjectionEventContext.Empty(new ObjectComparer(), _projection.ForProjection(@event)) with
        {
            OperationType = _projection.GetOperationTypeFor(@event.Context.EventType),
            GenerationDelivery = _projection.GenerationDelivery,
            WriteImmediately = true
        };
        context = await new ResolveKey(_eventSequenceStorage, _sink, _formats, NullLogger<ResolveKey>.Instance).Perform(_projection, context);
        context = await new SetInitialState(_sink, NullLogger<SetInitialState>.Instance).Perform(_projection, context);
        context = await new HandleEvent(_eventSequenceStorage, _sink, NullLogger<HandleEvent>.Instance).Perform(_projection, context);
        await new SaveChanges(_writingSink, Substitute.For<IChangesetStorage>(), false, NullLogger<SaveChanges>.Instance).Perform(_projection, context);
    }

    [Fact] void should_write_the_parent_immediately() => _writingSink.Received(1).ApplyChangesImmediatelyWithResult(new Key("dept-a", ArrayIndexers.NoIndexers), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), (EventSequenceNumber)10UL, Arg.Any<SinkWriteMode>());
    [Fact] void should_not_buffer_the_parent_write() => _writingSink.DidNotReceive().ApplyChangesWithResult(Arg.Any<Key>(), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), Arg.Any<EventSequenceNumber>(), Arg.Any<SinkWriteMode>());
}
