// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Changes.for_Changeset.when_adding_children_with_an_ordering;

public class and_the_store_keeps_times_of_day_as_text : Specification
{
    static readonly PropertyPath _itemsProperty = new("[items]");
    static readonly PropertyPath _idProperty = new("id");
    static readonly PropertyPath _timeProperty = new("[items].time");
    static readonly TimeOnly _time = new(12, 30, 15);
    static readonly TimeOnly _aTickLater = _time.Add(TimeSpan.FromTicks(1));
    string _asText;
    string _asDate;
    string _setLater;

    void Because()
    {
        _asText = IdsAfterAdding(new Changeset<object, ExpandoObject>(Substitute.For<IObjectComparer>(), new object(), new ExpandoObject()) { KeepsTimesOfDayAsText = true });
        _asDate = IdsAfterAdding(new Changeset<object, ExpandoObject>(Substitute.For<IObjectComparer>(), new object(), new ExpandoObject()));

        var changeset = new Changeset<object, ExpandoObject>(Substitute.For<IObjectComparer>(), new object(), new ExpandoObject()) { KeepsTimesOfDayAsText = true };
        IdsAfterAdding(changeset);
        changeset.SetProperties([SetTime(_time.Add(TimeSpan.FromTicks(2)))], IndexersFor("b"));
        _setLater = IdsIn(changeset);
    }

    [Fact] void should_order_children_a_tick_apart_by_their_time() => _asText.ShouldEqual("b,a");
    [Fact] void should_order_them_by_identifier_when_the_store_keeps_dates() => _asDate.ShouldEqual("a,b");
    [Fact] void should_order_again_when_a_later_change_sets_the_time() => _setLater.ShouldEqual("a,b");

    static string IdsAfterAdding(Changeset<object, ExpandoObject> changeset)
    {
        var ordering = new ChildrenOrdering(ChildrenPlacement.Sorted, new("time"));
        changeset.AddChild<ExpandoObject>(_itemsProperty, _idProperty, "a", [SetTime(_aTickLater)], IndexersFor("a"), ordering: ordering);
        changeset.AddChild<ExpandoObject>(_itemsProperty, _idProperty, "b", [SetTime(_time)], IndexersFor("b"), ordering: ordering);
        return IdsIn(changeset);
    }

    static string IdsIn(Changeset<object, ExpandoObject> changeset) =>
        string.Join(',', ((IEnumerable<object>)((IDictionary<string, object?>)changeset.CurrentState)["items"]!)
            .Select(_ => (string)((IDictionary<string, object?>)_)["id"]!));

    static ArrayIndexers IndexersFor(string id) => new([new ArrayIndexer(_itemsProperty, _idProperty, id)]);

    static PropertyMapper<object, ExpandoObject> SetTime(TimeOnly time) => (_, target, indexers) =>
    {
        _timeProperty.SetValue(target, time, indexers);
        return new PropertyDifference(_timeProperty, null, time, indexers);
    };
}
