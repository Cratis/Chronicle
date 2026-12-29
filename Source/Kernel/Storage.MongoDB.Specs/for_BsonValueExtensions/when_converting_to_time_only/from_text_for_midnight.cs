// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.for_BsonValueExtensions.when_converting_to_time_only;

public class from_text_for_midnight : Specification
{
    object? _result;

    void Because() => _result = new BsonString("00:00:00.0000000").ToTargetType(typeof(TimeOnly));

    [Fact] void should_be_midnight() => _result.ShouldEqual(TimeOnly.MinValue);
}
