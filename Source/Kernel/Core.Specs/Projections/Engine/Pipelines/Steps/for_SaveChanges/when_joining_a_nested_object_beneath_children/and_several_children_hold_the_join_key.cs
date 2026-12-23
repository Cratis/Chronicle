// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_joining_a_nested_object_beneath_children;

public class and_several_children_hold_the_join_key : given.a_nested_join_beneath_children
{
    string? _firstName;

    void Establish()
    {
        StoreDepartment("dept-a", Employee("e1", "c1"), Employee("e2", "c1"), Employee("e3", "c2"));
        StoreDepartment("dept-b", Employee("e4", "c1"));
        StoreDepartment("dept-c", Employee("c1", "c9"));
    }

    async Task Because()
    {
        await Project(CompanyRenamed("c1", "Acme", 10));
        _firstName = CompanyName("dept-a", "e1");
        await Project(CompanyRenamed("c1", "Acme Two", 11));
    }

    [Fact] void should_apply_the_first_join() => _firstName.ShouldEqual("Acme");
    [Fact] void should_apply_the_later_join_to_every_matching_child_of_every_parent() =>
        (CompanyName("dept-a", "e1"), CompanyName("dept-a", "e2"), CompanyName("dept-b", "e4")).ShouldEqual(("Acme Two", "Acme Two", "Acme Two"));
    [Fact] void should_leave_a_child_holding_another_join_key_unchanged() => CompanyName("dept-a", "e3").ShouldEqual("Original");
    [Fact] void should_not_match_a_child_whose_identifier_equals_the_join_key() => CompanyName("dept-c", "c1").ShouldEqual("Original");
    [Fact] void should_not_fail_any_partition() => _result.FailedPartitions.ShouldBeEmpty();
}
