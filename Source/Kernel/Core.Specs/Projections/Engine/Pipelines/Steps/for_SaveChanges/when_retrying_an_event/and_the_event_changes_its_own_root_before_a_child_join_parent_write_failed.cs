// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Changes;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_retrying_an_event;

/// <summary>
/// The event counts on the root it identifies, and renames a company nested in a child of another root. The write to that other root fails once.
/// </summary>
public class and_the_event_changes_its_own_root_before_a_child_join_parent_write_failed : when_joining_a_nested_object_beneath_children.given.a_nested_join_beneath_children
{
    const string OwnRoot = "c1";
    const string Parent = "dept-a";
    ISink _failingSink;
    bool _failParentWrite = true;
    Exception _failure;
    long _countAfterFailure;

    protected override string Schema => """
        {"type":"object","properties":{
          "id":{"type":"string"},
          "renames":{"type":"integer","format":"int64"},
          "employees":{"type":"array","items":{"type":"object","properties":{
            "id":{"type":"string"},
            "address":{"type":"object","properties":{"companyId":{"type":"string"},"companyName":{"type":"string"}}}
          }}}
        }}
        """;

    async Task Establish()
    {
        _projection.Dispose();
        _definition = _definition with
        {
            From = new Dictionary<EventType, FromDefinition>
            {
                [_companyRenamed] = new(new Dictionary<PropertyPath, string> { ["renames"] = "$count" }, PropertyExpression.NotSet, null)
            }
        };
        _projection = (Projection)await _factory.Create(_eventStore, _namespace, _definition, _readModel, []);
        StoreDepartment(OwnRoot);
        StoreDepartment(Parent, Employee("e1", OwnRoot));

        ISink stored = _sink;
        _failingSink = Substitute.For<ISink>();
        _failingSink.FindOrDefault(Arg.Any<Key>()).Returns(call => stored.FindOrDefault(call.Arg<Key>()));
        _failingSink.FindKeysHoldingChild(Arg.Any<ChildRemovedFromAll>()).Returns(call => stored.FindKeysHoldingChild(call.Arg<ChildRemovedFromAll>()));
        _failingSink.ApplyChangesWithResult(Arg.Any<Key>(), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), Arg.Any<EventSequenceNumber>(), Arg.Any<SinkWriteMode>())
            .Returns(call =>
            {
                if (_failParentWrite && Equals(call.Arg<Key>().Value, Parent))
                {
                    _failParentWrite = false;
                    return Task.FromException<SinkWriteResult>(new IOException("The parent write failed"));
                }

                return stored.ApplyChangesWithResult(call.ArgAt<Key>(0), call.ArgAt<IChangeset<AppendedEvent, ExpandoObject>>(1), call.ArgAt<EventSequenceNumber>(2), call.ArgAt<SinkWriteMode>(3));
            });
    }

    async Task Because()
    {
        _failure = await Catch.Exception(Deliver);
        _countAfterFailure = Renames();
        await Deliver();
    }

    [Fact] void should_fail_the_first_delivery() => _failure.ShouldBeOfExactType<IOException>();
    [Fact] void should_have_saved_its_own_root_in_the_first_delivery() => _countAfterFailure.ShouldEqual(1L);
    [Fact] void should_count_the_event_once_on_its_own_root() => Renames().ShouldEqual(1L);
    [Fact] void should_rename_the_company_in_the_other_root() => CompanyName(Parent, "e1").ShouldEqual("Acme");

    async Task Deliver()
    {
        var @event = CompanyRenamed(OwnRoot, "Acme", 10);
        var context = ProjectionEventContext.Empty(new ObjectComparer(), _projection.ForProjection(@event)) with
        {
            OperationType = _projection.GetOperationTypeFor(_companyRenamed),
            GenerationDelivery = _projection.GenerationDelivery
        };
        context = await new ResolveKey(_eventSequenceStorage, _failingSink, _formats, NullLogger<ResolveKey>.Instance).Perform(_projection, context);
        context = await new SetInitialState(_failingSink, NullLogger<SetInitialState>.Instance).Perform(_projection, context);
        context = await new HandleEvent(_eventSequenceStorage, _failingSink, NullLogger<HandleEvent>.Instance).Perform(_projection, context);
        await new SaveChanges(_failingSink, Substitute.For<IChangesetStorage>(), false, NullLogger<SaveChanges>.Instance).Perform(_projection, context);
    }

    long Renames() => ((IDictionary<string, object?>)_sink.Collection[OwnRoot]).TryGetValue("renames", out var renames) ? Convert.ToInt64(renames) : 0L;
}
