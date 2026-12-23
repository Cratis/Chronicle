// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Schemas;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.for_ExpandoObjectConverter.when_converting_times;

public class from_text_in_another_form : Specification
{
    IDictionary<string, object?> _result;

    void Because() => _result = new ExpandoObjectConverter(new TypeFormats()).ToExpandoObject(
        new BsonDocument { ["time"] = "23:59:59" },
        JsonSchema.FromType<TypeWithTimes>());

    [Fact] void should_leave_out_the_property() => _result.ContainsKey("time").ShouldBeFalse();
}
