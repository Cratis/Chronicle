// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.for_ExpandoObjectConverter;

public class when_converting_bson_document_with_nested_child_having_both_mongo_id_and_id_to_expando_object : given.an_expando_object_converter_with_children_having_id_camel_case_schema
{
    static readonly Guid _parentId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    static readonly Guid _mongoId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    static readonly Guid _authoredId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void should_keep_the_mongo_id_whichever_field_comes_first(bool mongoIdFirst)
    {
        var mongoId = new BsonElement("_id", new BsonBinaryData(_mongoId, GuidRepresentation.Standard));
        var authoredId = new BsonElement("id", new BsonBinaryData(_authoredId, GuidRepresentation.Standard));
        var child = mongoIdFirst ? new BsonDocument { mongoId, authoredId } : new BsonDocument { authoredId, mongoId };
        child.Add("name", "Child Name");
        var source = new BsonDocument
        {
            { "_id", new BsonBinaryData(_parentId, GuidRepresentation.Standard) },
            { "items", new BsonArray { child } }
        };

        dynamic result = converter.ToExpandoObject(source, schema);

        ((Guid)result.items[0].id).ShouldEqual(_mongoId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void should_keep_the_mongo_id_without_a_schema_whichever_field_comes_first(bool mongoIdFirst)
    {
        var mongoId = new BsonElement("_id", "mongo");
        var authoredId = new BsonElement("id", "authored");
        var child = mongoIdFirst ? new BsonDocument { mongoId, authoredId } : new BsonDocument { authoredId, mongoId };
        var source = new BsonDocument
        {
            { "_id", new BsonBinaryData(_parentId, GuidRepresentation.Standard) },
            { "unknown", new BsonArray { child } }
        };

        dynamic result = converter.ToExpandoObject(source, schema);

        ((string)((IDictionary<string, object>)((object[])result.unknown)[0])["id"]).ShouldEqual("mongo");
    }
}
