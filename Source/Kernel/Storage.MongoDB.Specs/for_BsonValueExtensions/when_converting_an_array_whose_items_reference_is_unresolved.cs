// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Schemas;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.for_BsonValueExtensions;

public class when_converting_an_array_whose_items_reference_is_unresolved : Specification
{
    BsonValue _result;

    void Because()
    {
        var schema = JsonSchema.FromJson("""{"type":["array","null"],"items":{"$ref":"#/properties/missing/items","title":"DeclaredRole"}}""");

        _result = new[] { "first", "second" }.ToBsonValueBasedOnSchemaPropertyType(schema);
    }

    [Fact] void should_convert_every_item_by_its_runtime_type() => _result.AsBsonArray.Select(_ => _.AsString).ShouldEqual(["first", "second"]);
}
