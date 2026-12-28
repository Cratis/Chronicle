// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Changes.for_Changeset.when_adding_children;

public class and_a_child_with_the_same_key_was_added_to_another_collection : given.a_changeset_with_an_items_collection
{
    static readonly PropertyPath _otherItemsProperty = new("[otherItems]");

    void Establish() => _changeset.AddChild<ExpandoObject>(_itemsProperty, _idProperty, "p", [], IndexersFor("p"));

    void Because() => _changeset.AddChild<ExpandoObject>(
        _otherItemsProperty,
        _idProperty,
        "p",
        [],
        new ArrayIndexers([new ArrayIndexer(_otherItemsProperty, _idProperty, "p")]));

    [Fact] void should_record_a_child_for_each_collection() => _changeset.Changes.OfType<ChildAdded>().Select(_ => _.ChildrenProperty).ShouldContainOnly(_itemsProperty, _otherItemsProperty);
    [Fact] void should_keep_the_child_in_the_first_collection() => Items.Count().ShouldEqual(1);
}
