// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkTimeModes;

public class when_the_format_is_not_known : given.sink_time_modes
{
    TimeOfDayFormat _current;

    void Establish() => Holds(Primary, TimeOfDayFormat.Text);

    void Because() => _current = _modes.Current.Format;

    [Fact] void should_answer_the_requested_mode() => _current.ShouldEqual(TimeOfDayFormat.Date);
    [Fact] void should_not_ask_the_server() => _lookups.ShouldBeEmpty();
}
