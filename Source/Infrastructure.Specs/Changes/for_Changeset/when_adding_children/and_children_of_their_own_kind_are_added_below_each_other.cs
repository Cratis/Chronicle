// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Changes.for_Changeset.when_adding_children;

public class and_children_of_their_own_kind_are_added_below_each_other : given.a_changeset_with_an_items_collection
{
    IEnumerable<ChildAdded> _added;

    void Establish()
    {
        var initialState = new ExpandoObject();
        ((IDictionary<string, object?>)initialState)["items"] = new List<object> { Item("r", Item("a"), Item("b")) };
        _changeset = new Changeset<object, ExpandoObject>(Substitute.For<IObjectComparer>(), new object(), initialState);
    }

    void Because()
    {
        _changeset.AddChild<ExpandoObject>(_itemsProperty, _idProperty, "b", [], Levels("r", "a", "b"));
        _changeset.AddChild<ExpandoObject>(_itemsProperty, _idProperty, "a", [], Levels("r", "b", "a"));
        _added = _changeset.Changes.OfType<ChildAdded>();
    }

    [Fact] void should_record_both_children() => string.Join(',', _added.Select(_ => _.Key)).ShouldEqual("b,a");
    [Fact] void should_not_carry_one_child_in_the_other() => _added.Any(_ => ((IDictionary<string, object?>)_.Child).ContainsKey("items")).ShouldBeFalse();

    static ArrayIndexers Levels(params string[] keys) => new(keys.Select(_ => new ArrayIndexer(_itemsProperty, _idProperty, _)));

    static ExpandoObject Item(string id, params ExpandoObject[] items)
    {
        var item = new ExpandoObject();
        ((IDictionary<string, object?>)item)["id"] = id;
        ((IDictionary<string, object?>)item)["items"] = items.Cast<object>().ToList();
        return item;
    }
}
