// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_MongoDBConverter.when_getting_the_stored_child_identifier;

public class and_a_part_is_declared_as_a_guid : given.a_converter_with_a_composite_child_key_schema
{
    readonly Guid _guid = new("00000000-0000-0000-0000-000000000001");
    ExpandoObject _child;
    ExpandoObject _lookup;
    BsonValue _identifier;

    void Establish()
    {
        _lookup = new ExpandoObject();
        ((IDictionary<string, object?>)_lookup)["tenant"] = _guid.ToString();
        var key = new ExpandoObject();
        ((IDictionary<string, object?>)key)["tenant"] = _guid;
        _child = new ExpandoObject();
        ((IDictionary<string, object?>)_child)["key"] = key;
    }

    void Because() => _identifier = _converter.ToStoredChildIdentifier(_lookup, _identifierPath);

    [Fact] void should_match_the_key_emitted_by_the_write_path() => _identifier.ShouldEqual(_expandoObjectConverter.ToBsonDocument(_child, _itemSchema)["key"]);
    [Fact] void should_encode_the_part_as_a_guid() => _identifier["tenant"].AsBsonBinaryData.ToGuid().ShouldEqual(_guid);
}
