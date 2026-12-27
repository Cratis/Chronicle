// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;

namespace Cratis.Chronicle.Changes.for_Changeset.when_adding_children;

public class and_a_grandchild_belongs_to_a_child_added_in_this_changeset : given.a_changeset_with_two_parents
{
    IEnumerable<ChildAdded> _added;

    void Establish()
    {
        _changeset.AddChild<ExpandoObject>(_childrenProperty, _idProperty, "p1", [], ChildOf("p1", "p1"));
        _changeset.AddChild<ExpandoObject>(_childrenProperty, _idProperty, "c", [], ChildOf("p1", "c"));
    }

    void Because()
    {
        _changeset.AddChild<ExpandoObject>(_grandchildrenProperty, _idProperty, "g", [SetName("first")], GrandchildOf("p1", "p1", "g"));
        _changeset.AddChild<ExpandoObject>(_grandchildrenProperty, _idProperty, "g", [SetName("second")], GrandchildOf("p1", "c", "g"));
        _changeset.AddChild<ExpandoObject>(_grandchildrenProperty, _idProperty, "h", [], GrandchildOf("p1", "c", "h"));
        _added = _changeset.Changes.OfType<ChildAdded>();
    }

    [Fact] void should_only_record_the_children() => _added.Count(_ => _.ChildrenProperty == _childrenProperty).ShouldEqual(_added.Count());
    [Fact] void should_carry_the_grandchild_in_the_child_with_the_key_of_its_parent() => GrandchildrenIn(_added.First()).Single()["name"].ShouldEqual("first");
    [Fact] void should_carry_every_grandchild_in_the_child_with_its_own_key() => string.Join(',', GrandchildrenIn(_added.Last()).Select(_ => _["id"])).ShouldEqual("g,h");
}
