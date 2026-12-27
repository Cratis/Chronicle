// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_joining_a_nested_object_beneath_children;

public class and_the_mapping_of_the_second_parent_fails : given.a_nested_join_beneath_children
{
    Exception _failure;
    object? _totalAfterTheFailure;

    protected override string Schema => """
        {"type":"object","properties":{
          "id":{"type":"string"},
          "employees":{"type":"array","items":{"type":"object","properties":{
            "id":{"type":"string"},
            "address":{"type":"object","properties":{"companyId":{"type":"string"},"total":{"type":"number","format":"decimal"}}}
          }}}
        }}
        """;

    protected override ChildrenDefinition Employees()
    {
        var address = Children(
            new Dictionary<EventType, FromDefinition>
            {
                [_employeeHired] = new(new Dictionary<PropertyPath, string> { ["companyId"] = "companyId" }, "employeeId", "departmentId")
            },
            new Dictionary<EventType, JoinDefinition>
            {
                [_companyRenamed] = new("companyId", new Dictionary<PropertyPath, string> { ["total"] = $"{WellKnownExpressions.Add}(amount)" }, PropertyExpression.NotSet)
            });
        return Children(
            new Dictionary<EventType, FromDefinition>
            {
                [_employeeHired] = new(new Dictionary<PropertyPath, string>(), "employeeId", "departmentId")
            },
            new Dictionary<EventType, JoinDefinition>(),
            new Dictionary<PropertyPath, ChildrenDefinition> { ["address"] = address });
    }

    void Establish()
    {
        StoreDepartment("dept-a", EmployeeWithTotal("e1", 5m));
        StoreDepartment("dept-b", EmployeeWithTotal("e2", decimal.MaxValue));
    }

    async Task Because()
    {
        var added = new AppendedEvent(
            EventContext.EmptyWithEventSourceId("c1") with { EventType = _companyRenamed, SequenceNumber = 10 },
            new { amount = 1m }.AsExpandoObject());
        _failure = await Catch.Exception(() => Project(added));
        _totalAfterTheFailure = Total("dept-a");
        StoreDepartment("dept-b", EmployeeWithTotal("e2", 20m));
        await Project(added);
    }

    [Fact] void should_fail_the_event() => _failure.ShouldNotBeNull();
    [Fact] void should_not_change_the_first_parent_when_the_event_fails() => _totalAfterTheFailure.ShouldEqual(5m);
    [Fact] void should_apply_the_retried_event_once_to_the_first_parent() => Total("dept-a").ShouldEqual(6m);
    [Fact] void should_apply_the_retried_event_to_the_second_parent() => Total("dept-b").ShouldEqual(21m);

    static ExpandoObject EmployeeWithTotal(string id, decimal total) =>
        new { id, address = new { companyId = "c1", total } }.AsExpandoObject();

    object? Total(string department)
    {
        var employees = (IEnumerable<object?>)((IDictionary<string, object?>)_sink.Collection[department])["employees"]!;
        var employee = employees.Cast<IDictionary<string, object?>>().Single();
        return ((IDictionary<string, object?>)employee["address"]!)["total"];
    }
}
