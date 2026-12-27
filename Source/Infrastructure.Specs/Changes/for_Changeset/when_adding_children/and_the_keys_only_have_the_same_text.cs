// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;

namespace Cratis.Chronicle.Changes.for_Changeset.when_adding_children;

public class and_the_keys_only_have_the_same_text : given.a_changeset_with_an_items_collection
{
    static readonly Guid _key = Guid.Parse("0f0c6c5e-6d0a-4c0e-9d3e-2f6f7a1b8c9d");

    void Establish() => _changeset.AddChild<ExpandoObject>(_itemsProperty, _idProperty, _key, [], IndexersFor(_key));

    void Because() => _changeset.AddChild<ExpandoObject>(_itemsProperty, _idProperty, _key.ToString(), [], IndexersFor(_key.ToString()));

    [Fact] void should_keep_both_children_in_the_state() => Items.Count().ShouldEqual(2);
    [Fact] void should_record_both_children() => _changeset.Changes.OfType<ChildAdded>().Count().ShouldEqual(2);
}
