// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.Sinks.Overlays.for_OverlayKeys;

public class when_canonicalizing_times : Specification
{
    static readonly TimeOnly _time = new(23, 59, 30);
    static readonly DateTimeOffset _instant = new(2026, 12, 24, 8, 30, 45, TimeSpan.Zero);

    [Fact] void should_tell_times_with_the_same_default_text_apart() => TextOf(_time).ShouldNotEqual(TextOf(new TimeOnly(23, 59)));
    [Fact] void should_give_times_the_store_keeps_as_the_same_value_the_same_text() => OverlayKeys.Canonical(KeyOf(_time.Add(TimeSpan.FromTicks(1))), Seconds).ShouldEqual(OverlayKeys.Canonical(KeyOf(_time), Seconds));
    [Fact] void should_give_the_same_instant_the_same_text_as_a_date_and_with_an_offset() => TextOf(_instant.UtcDateTime).ShouldEqual(TextOf(_instant));
    [Fact] void should_give_the_same_instant_the_same_text_whatever_the_offset() => TextOf(_instant.ToOffset(TimeSpan.FromHours(2))).ShouldEqual(TextOf(_instant));
    [Fact] void should_not_give_a_time_the_text_of_its_ticks() => TextOf(_time).ShouldNotEqual(TextOf(_time.Ticks));
    [Fact] void should_not_give_a_time_of_day_the_text_of_an_instant() => TextOf(_time).ShouldNotEqual(TextOf(new DateTime(_time.Ticks, DateTimeKind.Utc)));
    [Fact] void should_keep_the_default_text_of_a_key_that_is_not_a_time() => TextOf("orders").ShouldEqual(OverlayKeys.DefaultText(KeyOf("orders")));
    [Fact] void should_keep_the_default_text_of_a_composite_key_with_a_time() => TextOf(Composite()).ShouldEqual(OverlayKeys.DefaultText(KeyOf(Composite())));

    static long Seconds(object time) => TimeValues.Ticks(time) / TimeSpan.TicksPerSecond;

    static string TextOf(object value) => OverlayKeys.Canonical(KeyOf(value), TimeValues.Ticks);

    static Key KeyOf(object value) => new(value, ArrayIndexers.NoIndexers);

    static ExpandoObject Composite()
    {
        var composite = new ExpandoObject();
        ((IDictionary<string, object?>)composite)["at"] = _time;
        return composite;
    }
}
