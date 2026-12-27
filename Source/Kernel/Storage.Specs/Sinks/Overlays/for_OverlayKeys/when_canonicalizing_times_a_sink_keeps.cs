// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.Sinks.Overlays.for_OverlayKeys;

public class when_canonicalizing_times_a_sink_keeps : Specification
{
    const long Number = 86_370_000;
    static readonly TimeOnly _time = new(23, 59, 30);
    static readonly DateTime _instant = new(2026, 12, 24, 8, 30, 45, DateTimeKind.Utc);
    ISink _asNumbers;
    ISink _asText;

    void Establish()
    {
        _asNumbers = SinkKeeping(false);
        _asText = SinkKeeping(true);
    }

    [Fact] void should_keep_the_text_of_a_time_of_day() => TextOf(_time, _asNumbers).ShouldEqual("~t1:86370000");
    [Fact] void should_give_a_time_of_day_kept_as_text_another_text_for_the_same_number() => TextOf(_time, _asText).ShouldEqual("~t2:86370000");
    [Fact] void should_keep_the_text_of_an_instant() => TextOf(_instant, _asNumbers).ShouldEqual("~i1:86370000");
    [Fact] void should_keep_the_text_of_an_instant_in_a_sink_keeping_times_of_day_as_text() => TextOf(_instant, _asText).ShouldEqual("~i1:86370000");
    [Fact] void should_keep_the_text_of_a_time_of_day_kept_with_every_digit_by_other_stores() => OverlayKeys.Canonical(KeyOf(_time), TimeValues.Ticks).ShouldEqual("~t1:863700000000");

    static ISink SinkKeeping(bool timeOfDayAsText)
    {
        var sink = Substitute.For<ISink>();
        sink.KeptTime(Arg.Any<object>()).Returns(Number);
        sink.KeepsTimeOfDayAsText.Returns(timeOfDayAsText);
        return sink;
    }

    static string TextOf(object value, ISink sink) => OverlayKeys.Canonical(KeyOf(value), sink);

    static Key KeyOf(object value) => new(value, ArrayIndexers.NoIndexers);
}
