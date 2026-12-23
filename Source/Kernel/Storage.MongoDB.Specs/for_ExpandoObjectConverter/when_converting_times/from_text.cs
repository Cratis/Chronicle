// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Schemas;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.for_ExpandoObjectConverter.when_converting_times;

public class from_text : Specification
{
    static readonly TimeOnly _expected = new TimeOnly(23, 59, 59).Add(TimeSpan.FromTicks(1234567));

    IDictionary<string, object?> _result;
    IDictionary<string, object?> _resultForOtherText;

    void Because()
    {
        var converter = new ExpandoObjectConverter(new TypeFormats());
        var schema = JsonSchema.FromType<TypeWithTimes>();

        _result = converter.ToExpandoObject(
            new BsonDocument
            {
                ["time"] = "23:59:59.1234567",
                ["nullableTime"] = "23:59:59.1234567",
                ["times"] = new BsonArray { "23:59:59.1234567", new BsonDateTime(86399123) }
            },
            schema);
        _resultForOtherText = converter.ToExpandoObject(new BsonDocument { ["time"] = "23:59:59" }, schema);
    }

    [Fact] void should_read_the_property() => _result["time"].ShouldEqual(_expected);
    [Fact] void should_read_the_nullable_property() => _result["nullableTime"].ShouldEqual(_expected);
    [Fact] void should_read_text_and_dates_in_a_list() => ((IEnumerable<object>)_result["times"]!).ShouldEqual([_expected, new TimeOnly(23, 59, 59, 123)]);
    [Fact] void should_leave_out_a_property_with_text_in_another_form() => _resultForOtherText.ContainsKey("time").ShouldBeFalse();
}
