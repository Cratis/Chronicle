// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Services.for_RefusalLogThrottle;

public class when_refusals_repeat : Specification
{
    static readonly DateTimeOffset _start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    RefusalLogThrottle _throttle;
    bool _first;
    bool _second;
    bool _third;
    bool _afterTheWindow;
    int _suppressed;

    void Establish() => _throttle = new();

    void Because()
    {
        _first = _throttle.ShouldLog("key", _start, out _);
        _second = _throttle.ShouldLog("key", _start.AddSeconds(1), out _);
        _third = _throttle.ShouldLog("key", _start.AddSeconds(2), out _);
        _afterTheWindow = _throttle.ShouldLog("key", _start + RefusalLogThrottle.Window, out _suppressed);
    }

    [Fact] void should_log_the_first() => _first.ShouldBeTrue();
    [Fact] void should_not_log_repeats_inside_the_window() => (_second || _third).ShouldBeFalse();
    [Fact] void should_log_after_the_window() => _afterTheWindow.ShouldBeTrue();
    [Fact] void should_report_the_suppressed_count() => _suppressed.ShouldEqual(2);
}
