// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Dynamic;
using Cratis.Monads;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_joining_a_nested_object_beneath_children;

public class and_the_join_source_exists_when_the_child_is_added : given.a_nested_join_beneath_children
{
    void Establish()
    {
        StoreDepartment("dept-a");
        _eventSequenceStorage.TryGetLastEventBefore(_companyRenamed.Id, "c1", Arg.Any<EventSequenceNumber>())
            .Returns(_ => Task.FromResult(Catch<Option<AppendedEvent>>.Success(new Option<AppendedEvent>(CompanyRenamed("c1", "Acme", 3)))));
    }

    Task Because() => Project(new AppendedEvent(
        EventContext.EmptyWithEventSourceId("dept-a") with { EventType = _employeeHired, SequenceNumber = 5 },
        new { departmentId = "dept-a", employeeId = "e1", companyId = "c1" }.AsExpandoObject()));

    [Fact] void should_fill_the_joined_value_on_the_new_child() => CompanyName("dept-a", "e1").ShouldEqual("Acme");
}
