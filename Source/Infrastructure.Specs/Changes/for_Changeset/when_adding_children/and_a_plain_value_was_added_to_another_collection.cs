// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Changes.for_Changeset.when_adding_children;

public class and_a_plain_value_was_added_to_another_collection : given.a_changeset_with_an_items_collection
{
    static readonly PropertyPath _valuesProperty = new("[values]");

    void Establish() => _changeset.AddChild(_valuesProperty, "p");

    void Because() => _changeset.AddChild<ExpandoObject>(_itemsProperty, _idProperty, "p", [SetName("one")], IndexersFor("p"));

    [Fact] void should_record_a_child_for_each_collection() => _changeset.Changes.OfType<ChildAdded>().Select(_ => _.ChildrenProperty).ShouldContainOnly(_valuesProperty, _itemsProperty);
    [Fact] void should_add_the_child() => Items.Single()["name"].ShouldEqual("one");
}
