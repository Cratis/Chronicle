// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Services.for_RefusalLogThrottle;

public class when_more_distinct_refusals_than_the_budget_arrive : Specification
{
    static readonly DateTimeOffset _start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    RefusalLogThrottle _throttle;
    int _logged;
    bool _trackedKeyRepeated;
    bool _afterTheWindow;
    int _suppressed;

    void Establish() => _throttle = new();

    void Because()
    {
        for (var i = 0; i < RefusalLogThrottle.Budget + 5; i++)
        {
            if (_throttle.ShouldLog($"key-{i}", _start, out _)) _logged++;
        }

        _trackedKeyRepeated = _throttle.ShouldLog("key-0", _start.AddSeconds(1), out _);
        _afterTheWindow = _throttle.ShouldLog("another", _start + RefusalLogThrottle.Window, out _suppressed);
    }

    [Fact] void should_log_no_more_than_the_budget() => _logged.ShouldEqual(RefusalLogThrottle.Budget);
    [Fact] void should_keep_throttling_the_keys_it_tracks() => _trackedKeyRepeated.ShouldBeFalse();
    [Fact] void should_log_again_in_the_next_window() => _afterTheWindow.ShouldBeTrue();
    [Fact] void should_report_the_overflow() => _suppressed.ShouldEqual(5);
}
