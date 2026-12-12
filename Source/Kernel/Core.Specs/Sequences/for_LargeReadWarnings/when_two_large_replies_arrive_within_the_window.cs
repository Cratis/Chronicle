// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sequences.for_LargeReadWarnings;

public class when_two_large_replies_arrive_within_the_window : given.a_warning_recorder
{
    int _warningsWithinWindow;
    long _countWithinWindow;

    void Establish() => SetThresholds(0, 1);

    void Because()
    {
        Reply(Event(43, "ab"));
        _clock.Advance(TimeSpan.FromSeconds(59));
        Reply(Event(43, "ab"), Event(44, "cde"));
        _warningsWithinWindow = _logs.Count;
        _countWithinWindow = _counts.Sum(count => count.Value);
        _clock.Advance(TimeSpan.FromSeconds(1));
        Reply(Event(43, "ab"));
    }

    [Fact] void should_warn_only_once_in_the_first_window() => _warningsWithinWindow.ShouldEqual(1);
    [Fact] void should_count_both_large_replies_immediately() => _countWithinWindow.ShouldEqual(2L);
    [Fact] void should_report_the_suppressed_replies_in_the_next_warning()
    {
        _logs.Count.ShouldEqual(2);
        var second = _logs[1];
        second["SuppressedCount"].ShouldEqual(1L);
        second["SuppressedMaxEvents"].ShouldEqual(2);
        second["SuppressedMaxCharacters"].ShouldEqual(5L);
    }
}
