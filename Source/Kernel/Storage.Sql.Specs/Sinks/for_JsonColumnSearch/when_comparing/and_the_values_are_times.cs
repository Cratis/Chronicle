// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_JsonColumnSearch.when_comparing;

public class and_the_values_are_times : Specification
{
    static readonly TimeOnly _time = new(8, 30, 45);
    static readonly DateTime _dateTime = new(2026, 12, 24, 8, 30, 45, DateTimeKind.Utc);
    static readonly DateTimeOffset _instant = new(_dateTime);
    bool _otherSecond;
    bool _dateTimeOtherMillisecond;
    bool _instantOtherMillisecond;
    bool _finerThanStored;

    void Because()
    {
        _otherSecond = JsonColumnSearch.CompareLoose(new TimeOnly(8, 30, 1), _time);
        _dateTimeOtherMillisecond = JsonColumnSearch.CompareLoose(_dateTime, _dateTime.AddMilliseconds(1));
        _instantOtherMillisecond = JsonColumnSearch.CompareLoose(_instant, _instant.AddMilliseconds(1));
        _finerThanStored = JsonColumnSearch.CompareLoose(_time, _time.Add(TimeSpan.FromTicks(7)));
    }

    [Fact] void should_not_match_times_that_differ_in_seconds() => _otherSecond.ShouldBeFalse();
    [Fact] void should_not_match_dates_that_differ_in_milliseconds() => _dateTimeOtherMillisecond.ShouldBeFalse();
    [Fact] void should_not_match_instants_that_differ_in_milliseconds() => _instantOtherMillisecond.ShouldBeFalse();
    [Fact] void should_match_a_time_that_lost_its_finer_digits_in_storage() => _finerThanStored.ShouldBeTrue();
}
