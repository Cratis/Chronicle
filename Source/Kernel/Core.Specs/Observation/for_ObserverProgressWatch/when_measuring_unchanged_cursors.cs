// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_ObserverProgressWatch;

public class when_measuring_unchanged_cursors
{
    [Fact]
    void should_track_time_at_the_current_cursor_and_throttle_repeat_reports()
    {
        var watch = new ObserverProgressWatch();
        ObserverId id = "observer";
        var after = TimeSpan.FromMinutes(30);
        var start = DateTimeOffset.UnixEpoch;
        var firstDue = start + after;
        var cursors = new Dictionary<ObserverId, EventSequenceNumber> { [id] = 5 };
        watch.Observe(cursors, start);

        watch.DueForCheck(firstDue.AddTicks(-1), after).ShouldBeEmpty();
        watch.DueForCheck(firstDue, after).Single().ShouldEqual(id);
        watch.TimeUnchanged(id, firstDue).ShouldEqual(after);

        watch.Reported(id, firstDue);
        watch.DueForCheck((firstDue + after).AddTicks(-1), after).ShouldBeEmpty();
        watch.DueForCheck(firstDue + after, after).Single().ShouldEqual(id);

        cursors[id]++;
        watch.Observe(cursors, firstDue + after);
        watch.DueForCheck(firstDue + after, after).ShouldBeEmpty();
        watch.TimeUnchanged(id, firstDue + after).ShouldEqual(TimeSpan.Zero);
    }

    [Fact]
    void should_forget_an_observer_that_disappears_from_storage()
    {
        var watch = new ObserverProgressWatch();
        ObserverId id = "observer";
        var after = TimeSpan.FromMinutes(30);
        var start = DateTimeOffset.UnixEpoch;
        var cursors = new Dictionary<ObserverId, EventSequenceNumber> { [id] = 5 };
        watch.Observe(cursors, start);
        watch.Observe(new Dictionary<ObserverId, EventSequenceNumber>(), start + after);
        watch.Observe(cursors, start + after + after);

        watch.DueForCheck(start + after + after, after).ShouldBeEmpty();
    }
}
