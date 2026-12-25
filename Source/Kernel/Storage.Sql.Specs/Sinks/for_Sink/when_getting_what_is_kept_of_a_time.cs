// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink;

public class when_getting_what_is_kept_of_a_time : given.two_sinks_for_one_read_model
{
    static readonly TimeOnly _time = new TimeOnly(23, 59, 30).Add(TimeSpan.FromTicks(1_234_567));
    static readonly DateTimeOffset _instant = new DateTimeOffset(2026, 7, 24, 8, 30, 45, TimeSpan.Zero).AddTicks(1_234_567);

    [Fact] void should_give_a_time_of_day_cut_to_the_microsecond_the_same_number() => _sink.KeptTime(_time.Add(TimeSpan.FromTicks(-7))).ShouldEqual(_sink.KeptTime(_time));
    [Fact] void should_give_an_instant_cut_to_the_microsecond_the_same_number() => _sink.KeptTime(_instant.AddTicks(-7)).ShouldEqual(_sink.KeptTime(_instant));
    [Fact] void should_give_a_date_cut_to_the_microsecond_the_same_number() => _sink.KeptTime(_instant.UtcDateTime.AddTicks(-7)).ShouldEqual(_sink.KeptTime(_instant.UtcDateTime));
    [Fact] void should_tell_times_of_day_a_microsecond_apart() => _sink.KeptTime(_time.Add(TimeSpan.FromMicroseconds(1))).ShouldNotEqual(_sink.KeptTime(_time));
    [Fact] void should_tell_instants_a_microsecond_apart() => _sink.KeptTime(_instant.AddMicroseconds(1)).ShouldNotEqual(_sink.KeptTime(_instant));
}
