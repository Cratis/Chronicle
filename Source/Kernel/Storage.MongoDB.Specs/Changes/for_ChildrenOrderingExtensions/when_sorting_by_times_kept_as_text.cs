// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.MongoDB.Changes.for_ChildrenOrderingExtensions;

public class when_sorting_by_times_kept_as_text : Specification
{
    static readonly TimeOnly[] _times =
    [
        new TimeOnly(8, 30).Add(TimeSpan.FromTicks(1230002)),
        new TimeOnly(8, 30).Add(TimeSpan.FromTicks(1230001)),
        new TimeOnly(8, 30).Add(TimeSpan.FromTicks(1230003))
    ];

    List<object> _children;
    IEnumerable<string> _storedOrder;

    void Establish() => _children = [.. _times.Select(Child)];

    void Because()
    {
        _children.SortChildren(new ChildrenOrdering(ChildrenPlacement.Sorted, "at") { KeepsEveryTimeOfDayDigit = true });
        _storedOrder = _times.Select(time => time.ToBsonValue(TimeOfDayFormat.Text).AsString).Order(StringComparer.Ordinal).ToArray();
    }

    [Fact] void should_order_children_as_the_stored_text_orders() =>
        _children.Select(child => ((IDictionary<string, object?>)child)["at"].ToBsonValue(TimeOfDayFormat.Text).AsString).ShouldEqual(_storedOrder);

    static object Child(TimeOnly time)
    {
        var child = new ExpandoObject();
        ((IDictionary<string, object?>)child)["at"] = time;
        return child;
    }
}
