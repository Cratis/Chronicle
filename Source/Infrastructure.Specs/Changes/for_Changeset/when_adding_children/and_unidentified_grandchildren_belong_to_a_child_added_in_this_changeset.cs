// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Changes.for_Changeset.when_adding_children;

public class and_unidentified_grandchildren_belong_to_a_child_added_in_this_changeset : given.a_changeset_with_two_parents
{
    IEnumerable<ChildAdded> _added;

    void Establish() => _changeset.AddChild<ExpandoObject>(_childrenProperty, _idProperty, "c", [], ChildOf("p1", "c"));

    void Because()
    {
        _changeset.AddChild<ExpandoObject>(_grandchildrenProperty, PropertyPath.NotSet, "event", [SetName("first")], UnidentifiedGrandchildOf("p1", "c"));
        _changeset.AddChild<ExpandoObject>(_grandchildrenProperty, PropertyPath.NotSet, "event", [SetName("second")], UnidentifiedGrandchildOf("p1", "c"));
        _changeset.AddChild<ExpandoObject>(_grandchildrenProperty, PropertyPath.NotSet, "event", [], UnidentifiedGrandchildOf("p1", "c"));
        _added = _changeset.Changes.OfType<ChildAdded>();
    }

    [Fact] void should_only_record_the_child() => _added.Count().ShouldEqual(1);
    [Fact] void should_carry_every_grandchild_once() => GrandchildrenIn(_added.First()).Count().ShouldEqual(3);
    [Fact] void should_give_each_grandchild_its_own_values() => string.Join(',', GrandchildrenIn(_added.First()).Take(2).Select(_ => _["name"])).ShouldEqual("first,second");
}
