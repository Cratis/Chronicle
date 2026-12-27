// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Schemas;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.for_ExpandoObjectConverter.when_converting_times;

public class from_a_date_while_writing_text : Specification
{
    IDictionary<string, object?> _result;

    void Because() => _result = new ExpandoObjectConverter(new TypeFormats(), TimeOfDayFormat.Text).ToExpandoObject(
        new BsonDocument("time", new BsonDateTime(86399123)),
        JsonSchema.FromType<TypeWithTimes>());

    [Fact] void should_read_the_time() => _result["time"].ShouldEqual(new TimeOnly(23, 59, 59, 123));
}
