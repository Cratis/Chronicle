// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Schemas;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.for_ExpandoObjectConverter.when_converting_times;

public class to_bson_document : Specification
{
    static readonly BsonDateTime _expected = new(86399123);

    BsonDocument _result;

    void Because()
    {
        var time = new TimeOnly(23, 59, 59).Add(TimeSpan.FromTicks(1234567));
        dynamic source = new ExpandoObject();
        source.time = time;
        source.nullableTime = time;
        source.times = new[] { time };

        _result = new ExpandoObjectConverter(new TypeFormats()).ToBsonDocument((ExpandoObject)source, JsonSchema.FromType<TypeWithTimes>());
    }

    [Fact] void should_write_the_property_as_a_date() => _result["time"].ShouldEqual(_expected);
    [Fact] void should_write_the_nullable_property_as_a_date() => _result["nullableTime"].ShouldEqual(_expected);
    [Fact] void should_write_the_list_items_as_dates() => _result["times"].AsBsonArray.ShouldEqual([_expected]);
}
