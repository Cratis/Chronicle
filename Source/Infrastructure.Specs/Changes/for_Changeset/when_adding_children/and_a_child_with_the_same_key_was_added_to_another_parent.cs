// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;

namespace Cratis.Chronicle.Changes.for_Changeset.when_adding_children;

public class and_a_child_with_the_same_key_was_added_to_another_parent : given.a_changeset_with_two_parents
{
    IEnumerable<ChildAdded> _added;

    void Establish()
    {
        _changeset.AddChild<ExpandoObject>(_childrenProperty, _idProperty, "c", [], ChildOf("p1", "c"));
        _changeset.AddChild<ExpandoObject>(_childrenProperty, _idProperty, "c", [], ChildOf("p2", "c"));
    }

    void Because()
    {
        _changeset.AddChild<ExpandoObject>(_grandchildrenProperty, _idProperty, "g", [SetName("name")], GrandchildOf("p2", "c", "g"));
        _added = _changeset.Changes.OfType<ChildAdded>();
    }

    [Fact] void should_record_a_child_for_each_parent() => _added.Count().ShouldEqual(2);
    [Fact] void should_not_carry_the_grandchild_in_the_child_of_the_other_parent() => GrandchildrenIn(_added.First()).ShouldBeEmpty();
    [Fact] void should_carry_the_grandchild_in_the_child_of_its_parent() => GrandchildrenIn(_added.Last()).Single()["name"].ShouldEqual("name");
}
