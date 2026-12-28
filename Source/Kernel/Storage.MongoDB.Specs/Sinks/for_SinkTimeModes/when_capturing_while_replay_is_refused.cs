// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkTimeModes;

public class when_capturing_while_replay_is_refused : given.sink_time_modes
{
    TimeOfDayFormat _captured;

    void Establish()
    {
        Holds(Primary, TimeOfDayFormat.Text);
        _collections.RefuseReplay();
    }

    async Task Because() => _captured = (await _modes.Capture()).Format;

    [Fact] void should_give_the_current_mode() => _captured.ShouldEqual(TimeOfDayFormat.Date);
    [Fact] void should_not_ask_the_server() => _lookups.ShouldBeEmpty();
}
