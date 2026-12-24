// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_BulkStateValueMatch;

public class when_comparing_times : Specification
{
    static readonly TimeOnly _time = new TimeOnly(8, 30, 45).Add(TimeSpan.FromTicks(1_234_567));
    static readonly DateTimeOffset _instantBefore1970 = new DateTimeOffset(1969, 12, 31, 23, 59, 58, TimeSpan.Zero).AddTicks(1_234_567);
    static readonly DateTime _dateTimeBefore1970 = _instantBefore1970.UtcDateTime;
    bool _otherSecond;
    bool _otherMillisecond;
    bool _storedTime;
    bool _storedInstant;
    bool _storedDateTime;

    void Because()
    {
        _otherSecond = BulkStateValueMatch.ValuesAreEqual(new TimeOnly(8, 30, 1), new TimeOnly(8, 30, 45));
        _otherMillisecond = BulkStateValueMatch.ValuesAreEqual(_instantBefore1970, _instantBefore1970.AddMilliseconds(1));
        _storedTime = BulkStateValueMatch.ValuesAreEqual(AsStored(_time), _time);
        _storedInstant = BulkStateValueMatch.ValuesAreEqual(AsStored(_instantBefore1970), _instantBefore1970);
        _storedDateTime = BulkStateValueMatch.ValuesAreEqual(AsStored(_dateTimeBefore1970), _dateTimeBefore1970);
    }

    [Fact] void should_not_match_times_that_differ_in_seconds() => _otherSecond.ShouldBeFalse();
    [Fact] void should_not_match_instants_that_differ_in_milliseconds() => _otherMillisecond.ShouldBeFalse();
    [Fact] void should_match_a_stored_time_with_the_time_it_came_from() => _storedTime.ShouldBeTrue();
    [Fact] void should_match_a_stored_instant_before_1970_with_the_instant_it_came_from() => _storedInstant.ShouldBeTrue();
    [Fact] void should_match_a_stored_date_before_1970_with_the_date_it_came_from() => _storedDateTime.ShouldBeTrue();

    static object AsStored(object value) => value.ToBsonValue().ToTargetType(value.GetType())!;
}
