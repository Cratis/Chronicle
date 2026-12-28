// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkTimeModes;

public class when_the_format_is_known : given.sink_time_modes
{
    bool _completedAtOnce;
    TimeOfDayFormat _captured;
    TimeOfDayFormat _current;

    async Task Establish()
    {
        Holds(Primary, TimeOfDayFormat.Text);
        await _modes.Capture();
        _lookups.Clear();
    }

    async Task Because()
    {
        var capture = _modes.Capture();
        _completedAtOnce = capture.IsCompletedSuccessfully;
        _captured = (await capture).Format;
        _current = _modes.Current.Format;
    }

    [Fact] void should_complete_synchronously() => _completedAtOnce.ShouldBeTrue();
    [Fact] void should_capture_the_known_mode() => _captured.ShouldEqual(TimeOfDayFormat.Text);
    [Fact] void should_answer_the_known_mode_as_current() => _current.ShouldEqual(TimeOfDayFormat.Text);
    [Fact] void should_not_ask_the_server_again() => _lookups.ShouldBeEmpty();
}
