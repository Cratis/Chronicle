// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink;

public class when_getting_what_is_kept_of_a_time_stored_as_text : given.a_child_removal_from_all
{
    static readonly TimeOnly _time = new TimeOnly(23, 59, 30).Add(TimeSpan.FromTicks(1_234_567));

    void Establish() => _converter.TimeOfDayFormat.Returns(TimeOfDayFormat.Text);

    [Fact] void should_give_a_time_of_day_and_what_is_read_back_the_same_number() =>
        _sink.KeptTime(_time.ToBsonValue(TimeOfDayFormat.Text).ToTargetType(typeof(TimeOnly))!).ShouldEqual(_sink.KeptTime(_time));
    [Fact] void should_tell_times_a_tick_apart() => _sink.KeptTime(_time.Add(TimeSpan.FromTicks(1))).ShouldNotEqual(_sink.KeptTime(_time));
    [Fact] void should_say_it_keeps_times_of_day_as_text() => _sink.KeepsTimeOfDayAsText.ShouldBeTrue();
    [Fact] void should_tell_cached_times_a_tick_apart() =>
        BulkStateValueMatch.ValuesAreEqual(_time.Add(TimeSpan.FromTicks(1)), _time, TimeOfDayFormat.Text).ShouldBeFalse();
}
