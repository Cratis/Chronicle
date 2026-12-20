// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Changes;
using Cratis.Chronicle.Storage.InMemory.Sinks;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_joining_a_nested_object_beneath_children.given;

public class a_nested_join_beneath_children : for_ProjectionFactory.when_creating.given.a_child_collection_projection
{
    protected static readonly EventType _employeeHired = new("EmployeeHired", EventTypeGeneration.First);
    protected static readonly EventType _companyRenamed = new("CompanyRenamed", EventTypeGeneration.First);
    protected readonly TypeFormats _formats = new();
    protected InMemorySink _sink;
    protected Projection _projection;
    protected ProjectionEventContext _result;

    async Task Establish()
    {
        _readModel.Schemas[ReadModelGeneration.First] = await JsonSchema.FromJsonAsync(Schema);
        _definition = _definition with { Children = new Dictionary<PropertyPath, ChildrenDefinition> { ["employees"] = Employees() } };
        _sink = new InMemorySink(_readModel, _formats);
        _projection = (Projection)await _factory.Create(_eventStore, _namespace, _definition, _readModel, []);
    }

    protected virtual string Schema => """
        {"type":"object","properties":{
          "id":{"type":"string"},
          "employees":{"type":"array","items":{"type":"object","properties":{
            "id":{"type":"string"},
            "address":{"type":"object","properties":{"companyId":{"type":"string"},"companyName":{"type":"string"}}}
          }}}
        }}
        """;

    protected static JoinDefinition JoinCompanyName() =>
        new("companyId", new Dictionary<PropertyPath, string> { ["companyName"] = "name" }, PropertyExpression.NotSet);

    protected virtual ChildrenDefinition Employees()
    {
        var address = Children(
            new Dictionary<EventType, FromDefinition>
            {
                [_employeeHired] = new(new Dictionary<PropertyPath, string> { ["companyId"] = "companyId" }, "employeeId", "departmentId")
            },
            new Dictionary<EventType, JoinDefinition> { [_companyRenamed] = JoinCompanyName() });
        return Children(
            new Dictionary<EventType, FromDefinition>
            {
                [_employeeHired] = new(new Dictionary<PropertyPath, string>(), "employeeId", "departmentId")
            },
            new Dictionary<EventType, JoinDefinition>(),
            new Dictionary<PropertyPath, ChildrenDefinition> { ["address"] = address });
    }

    void Destroy()
    {
        _projection.Dispose();
        _sink.Dispose();
    }

    protected static AppendedEvent CompanyRenamed(string companyId, string name, ulong sequenceNumber) =>
        new(
            EventContext.EmptyWithEventSourceId(companyId) with { EventType = _companyRenamed, SequenceNumber = sequenceNumber },
            new { name }.AsExpandoObject());

    protected static ExpandoObject Employee(string id, string companyId, string companyName = "Original") =>
        new { id, address = new { companyId, companyName } }.AsExpandoObject();

    protected void StoreDepartment(string id, params ExpandoObject[] employees)
    {
        // AsExpandoObject would turn the employees into plain dictionaries; the sink holds them as expando objects.
        var department = new ExpandoObject();
        var properties = (IDictionary<string, object?>)department;
        properties["id"] = id;
        properties["employees"] = employees.Cast<object>().ToList();
        _sink.Collection[id] = department;
    }

    protected string? CompanyName(string department, string employee, string nested = "address")
    {
        var employees = (IEnumerable<object?>)((IDictionary<string, object?>)_sink.Collection[department])["employees"]!;
        var match = employees.Cast<IDictionary<string, object?>>().Single(_ => Equals(_["id"], employee));
        var holder = nested.Split('.').Aggregate(match, (current, segment) => (IDictionary<string, object?>)current[segment]!);
        return holder["companyName"] as string;
    }

    protected async Task Project(AppendedEvent @event)
    {
        var context = ProjectionEventContext.Empty(new ObjectComparer(), _projection.ForProjection(@event)) with
        {
            OperationType = _projection.GetOperationTypeFor(@event.Context.EventType),
            GenerationDelivery = _projection.GenerationDelivery
        };
        context = await new ResolveKey(_eventSequenceStorage, _sink, _formats, NullLogger<ResolveKey>.Instance).Perform(_projection, context);
        context = await new SetInitialState(_sink, NullLogger<SetInitialState>.Instance).Perform(_projection, context);
        context = await new HandleEvent(_eventSequenceStorage, _sink, NullLogger<HandleEvent>.Instance).Perform(_projection, context);
        _result = await new SaveChanges(_sink, Substitute.For<IChangesetStorage>(), false, NullLogger<SaveChanges>.Instance).Perform(_projection, context);
    }

    protected static ChildrenDefinition Children(
        IReadOnlyDictionary<EventType, FromDefinition> from,
        IReadOnlyDictionary<EventType, JoinDefinition> join,
        IReadOnlyDictionary<PropertyPath, ChildrenDefinition>? nested = null) =>
        new(
            "id",
            from,
            join,
            new Dictionary<PropertyPath, ChildrenDefinition>(),
            new FromEveryDefinition(new Dictionary<PropertyPath, string>(), false),
            new Dictionary<EventType, RemovedWithDefinition>(),
            new Dictionary<EventType, RemovedWithJoinDefinition>(),
            AutoMap: AutoMap.Disabled,
            Nested: nested);
}
