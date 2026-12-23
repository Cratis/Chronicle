// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.for_BsonValueExtensions.when_converting_to_time_only;

public class from_bson_date : Specification
{
    object? _result;

    void Because() => _result = new BsonDateTime(86399123).ToTargetType(typeof(TimeOnly));

    [Fact] void should_keep_the_milliseconds() => _result.ShouldEqual(new TimeOnly(23, 59, 59, 123));
}
