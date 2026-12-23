// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.for_BsonValueExtensions.when_converting_to_time_only;

public class from_text_with_seven_fraction_digits : Specification
{
    object? _midnight;
    object? _lateEvening;

    void Because()
    {
        _midnight = new BsonString("00:00:00.0000000").ToTargetType(typeof(TimeOnly));
        _lateEvening = new BsonString("23:59:59.1234567").ToTargetType(typeof(TimeOnly));
    }

    [Fact] void should_read_midnight() => _midnight.ShouldEqual(TimeOnly.MinValue);
    [Fact] void should_keep_all_seven_digits() => _lateEvening.ShouldEqual(new TimeOnly(23, 59, 59).Add(TimeSpan.FromTicks(1234567)));
}
