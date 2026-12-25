// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Changes.for_ChildrenOrderingExtensions;

public class when_sorting_by_times_kept_as_text : Specification
{
    static readonly TimeOnly _first = new TimeOnly(8, 30).Add(TimeSpan.FromTicks(1230001));
    static readonly TimeOnly _second = new TimeOnly(8, 30).Add(TimeSpan.FromTicks(1230002));
    static readonly TimeOnly _third = new TimeOnly(8, 30).Add(TimeSpan.FromTicks(1230003));

    List<object> _children;

    void Establish() => _children = [Child(_second), Child(_first), Child(_third)];

    void Because() => _children.SortChildren(new ChildrenOrdering(ChildrenPlacement.Sorted, "at") { KeepsEveryTimeOfDayDigit = true });

    [Fact] void should_order_times_that_differ_below_a_millisecond() =>
        _children.Select(child => (TimeOnly)((IDictionary<string, object?>)child)["at"]!).ShouldEqual([_first, _second, _third]);

    static object Child(TimeOnly time)
    {
        var child = new ExpandoObject();
        ((IDictionary<string, object?>)child)["at"] = time;
        return child;
    }
}
