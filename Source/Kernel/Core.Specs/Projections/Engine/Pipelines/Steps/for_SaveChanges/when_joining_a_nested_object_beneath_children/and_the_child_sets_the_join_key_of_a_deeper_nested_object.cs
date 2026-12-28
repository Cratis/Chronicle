// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Properties;
using Cratis.Monads;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_joining_a_nested_object_beneath_children;

public class and_the_child_sets_the_join_key_of_a_deeper_nested_object : given.a_nested_join_beneath_children
{
    protected override string Schema => """
        {"type":"object","properties":{
          "id":{"type":"string"},
          "employees":{"type":"array","items":{"type":"object","properties":{
            "id":{"type":"string"},
            "address":{"type":"object","properties":{
              "billing":{"type":"object","properties":{"companyId":{"type":"string"},"companyName":{"type":"string"}}}
            }}
          }}}
        }}
        """;

    void Establish()
    {
        StoreDepartment("dept-a");
        _eventSequenceStorage.TryGetLastEventBefore(_companyRenamed.Id, "c1", Arg.Any<EventSequenceNumber>())
            .Returns(_ => Task.FromResult(Catch<Option<AppendedEvent>>.Success(new Option<AppendedEvent>(CompanyRenamed("c1", "Acme", 3)))));
    }

    Task Because() => Project(new AppendedEvent(
        EventContext.EmptyWithEventSourceId("dept-a") with { EventType = _employeeHired, SequenceNumber = 5 },
        new { departmentId = "dept-a", employeeId = "e1", companyId = "c1" }.AsExpandoObject()));

    [Fact] void should_fill_the_joined_value_on_the_deeper_nested_object_of_the_new_child() => CompanyName("dept-a", "e1", "address.billing").ShouldEqual("Acme");

    protected override ChildrenDefinition Employees() => Children(
        new Dictionary<EventType, FromDefinition>
        {
            [_employeeHired] = new(new Dictionary<PropertyPath, string> { ["address.billing.companyId"] = "companyId" }, "employeeId", "departmentId")
        },
        new Dictionary<EventType, JoinDefinition>(),
        new Dictionary<PropertyPath, ChildrenDefinition>
        {
            ["address"] = Children(
                new Dictionary<EventType, FromDefinition>(),
                new Dictionary<EventType, JoinDefinition>(),
                new Dictionary<PropertyPath, ChildrenDefinition>
                {
                    ["billing"] = Children(new Dictionary<EventType, FromDefinition>(), new Dictionary<EventType, JoinDefinition> { [_companyRenamed] = JoinCompanyName() })
                })
        });
}
