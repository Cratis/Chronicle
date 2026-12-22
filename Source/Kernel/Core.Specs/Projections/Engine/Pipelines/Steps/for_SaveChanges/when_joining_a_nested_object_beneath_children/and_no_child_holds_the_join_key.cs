// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_joining_a_nested_object_beneath_children;

public class and_no_child_holds_the_join_key : given.a_nested_join_beneath_children
{
    void Establish() => StoreDepartment("dept-a", Employee("e1", "c1"));

    Task Because() => Project(CompanyRenamed("c404", "Unknown", 10));

    [Fact] void should_leave_the_children_unchanged() => CompanyName("dept-a", "e1").ShouldEqual("Original");
    [Fact] void should_not_create_a_read_model() => _sink.Collection.Keys.ShouldContainOnly("dept-a");
}
