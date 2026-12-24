// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_JsonColumnSearch.when_comparing;

public class and_the_values_are_times : Specification
{
    static readonly TimeOnly _time = new(8, 30, 45);
    static readonly DateTime _dateTime = new(2026, 12, 24, 8, 30, 45, DateTimeKind.Utc);
    static readonly DateTimeOffset _instant = new(_dateTime);
    static readonly DateTimeOffset _before2000 = new(1999, 12, 31, 23, 59, 58, TimeSpan.Zero);
    bool _otherSecond;
    bool _dateTimeOtherMillisecond;
    bool _instantOtherMillisecond;
    bool _finerThanStored;
    bool _finerThanStoredBefore2000;

    void Because()
    {
        _otherSecond = JsonColumnSearch.CompareLoose(new TimeOnly(8, 30, 1), _time);
        _dateTimeOtherMillisecond = JsonColumnSearch.CompareLoose(_dateTime, _dateTime.AddMilliseconds(1));
        _instantOtherMillisecond = JsonColumnSearch.CompareLoose(_instant, _instant.AddMilliseconds(1));
        _finerThanStored = JsonColumnSearch.CompareLoose(_time, _time.Add(TimeSpan.FromTicks(7)));

        // Npgsql cuts towards the year 2000, so an earlier date is stored as the later microsecond.
        _finerThanStoredBefore2000 = JsonColumnSearch.CompareLoose(_before2000.AddTicks(1_234_570), _before2000.AddTicks(1_234_567));
    }

    [Fact] void should_not_match_times_that_differ_in_seconds() => _otherSecond.ShouldBeFalse();
    [Fact] void should_not_match_dates_that_differ_in_milliseconds() => _dateTimeOtherMillisecond.ShouldBeFalse();
    [Fact] void should_not_match_instants_that_differ_in_milliseconds() => _instantOtherMillisecond.ShouldBeFalse();
    [Fact] void should_match_a_time_that_lost_its_finer_digits_in_storage() => _finerThanStored.ShouldBeTrue();
    [Fact] void should_match_an_instant_before_2000_that_lost_its_finer_digits_in_storage() => _finerThanStoredBefore2000.ShouldBeTrue();
}
