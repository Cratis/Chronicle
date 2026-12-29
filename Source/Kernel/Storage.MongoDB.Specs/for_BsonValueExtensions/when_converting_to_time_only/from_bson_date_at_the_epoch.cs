// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.for_BsonValueExtensions.when_converting_to_time_only;

public class from_bson_date_at_the_epoch : Specification
{
    object? _result;

    void Because() => _result = new BsonDateTime(0).ToTargetType(typeof(TimeOnly));

    [Fact] void should_be_midnight() => _result.ShouldEqual(TimeOnly.MinValue);
}
