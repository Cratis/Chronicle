// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Changes.for_ChildrenSortValues.when_comparing;

public class times_of_day_kept_as_text : Specification
{
    static readonly TimeOnly _time = new(12, 30, 15);
    static readonly TimeOnly _aTickLater = _time.Add(TimeSpan.FromTicks(1));

    [Fact] void should_tell_a_single_tick_apart() => ChildrenSortValues.CompareWithTimesOfDayAsText(_time, _aTickLater).ShouldBeLessThan(0);
    [Fact] void should_order_them_among_strings() => ChildrenSortValues.CompareWithTimesOfDayAsText(_time, "12:30:15.0000001").ShouldBeLessThan(0);
    [Fact] void should_order_them_before_dates() => ChildrenSortValues.CompareWithTimesOfDayAsText(_time, DateTimeOffset.UnixEpoch).ShouldBeLessThan(0);
    [Fact] void should_still_compare_them_at_the_millisecond_when_kept_as_dates() => ChildrenSortValues.Compare(_time, _aTickLater).ShouldEqual(0);
}
