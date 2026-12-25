// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_MongoDBConverter;

public class when_converting_times_as_text : given.a_mongodb_converter_writing_times_as_text
{
    BsonValue _scalar;
    BsonValue _list;
    BsonValue _property;
    BsonValue _key;
    BsonValue _withoutSchema;
    MongoDBProperty _childProperty;

    void Because()
    {
        dynamic nested = new ExpandoObject();
        nested.time = _earlier;

        _scalar = _converter.ToBsonValue((object)_earlier);
        _list = _converter.ToBsonValue((object)new[] { _earlier });
        _property = _converter.ToBsonValue(_earlier, "time");
        _key = _converter.ToBsonValue(new Key(_earlier, ArrayIndexers.NoIndexers));
        _withoutSchema = _converter.ToBsonValue((object)(ExpandoObject)nested);
        _childProperty = _converter.ToMongoDBProperty(
            "[children].name",
            new ArrayIndexers([new ArrayIndexer("[children]", "id", _earlier)]));
    }

    [Fact] void should_convert_a_value() => _scalar.ShouldEqual(new BsonString(Earlier));
    [Fact] void should_convert_a_list() => _list.AsBsonArray.ShouldEqual([new BsonString(Earlier)]);
    [Fact] void should_convert_a_property() => _property.ShouldEqual(new BsonString(Earlier));
    [Fact] void should_convert_a_key() => _key.ShouldEqual(new BsonString(Earlier));
    [Fact] void should_convert_a_value_without_a_schema() => _withoutSchema["time"].ShouldEqual(new BsonString(Earlier));
    [Fact] void should_filter_the_child_on_the_stored_text() =>
        ((BsonDocumentArrayFilterDefinition<BsonDocument>)_childProperty.ArrayFilters.Single()).Document.ToJson().ShouldContain(Earlier);
}
