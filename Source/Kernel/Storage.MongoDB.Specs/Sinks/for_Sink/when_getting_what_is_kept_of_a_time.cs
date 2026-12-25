// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink;

public class when_getting_what_is_kept_of_a_time : given.a_child_removal_from_all
{
    static readonly TimeOnly _time = new TimeOnly(23, 59, 30).Add(TimeSpan.FromTicks(1_234_567));
    static readonly DateTimeOffset _instant = new DateTimeOffset(2026, 7, 24, 8, 30, 45, TimeSpan.Zero).AddTicks(1_234_567);

    [Fact] void should_give_a_time_of_day_and_what_is_read_back_the_same_number() => _sink.KeptTime(ReadBack(_time)).ShouldEqual(_sink.KeptTime(_time));
    [Fact] void should_give_an_instant_and_what_is_read_back_the_same_number() => _sink.KeptTime(ReadBack(_instant)).ShouldEqual(_sink.KeptTime(_instant));
    [Fact] void should_give_a_utc_date_and_what_is_read_back_the_same_number() => ShouldKeep(DateTimeKind.Utc);
    [Fact] void should_give_a_local_date_and_what_is_read_back_the_same_number() => ShouldKeep(DateTimeKind.Local);
    [Fact] void should_give_a_date_without_a_kind_and_what_is_read_back_the_same_number() => ShouldKeep(DateTimeKind.Unspecified);
    [Fact] void should_tell_times_a_millisecond_apart() => _sink.KeptTime(_time.Add(TimeSpan.FromMilliseconds(1))).ShouldNotEqual(_sink.KeptTime(_time));

    static object ReadBack(object time) => time.ToBsonValue().ToTargetType(time.GetType())!;

    void ShouldKeep(DateTimeKind kind)
    {
        var date = DateTime.SpecifyKind(_instant.UtcDateTime, kind);
        _sink.KeptTime(ReadBack(date)).ShouldEqual(_sink.KeptTime(date));
    }
}
