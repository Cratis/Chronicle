// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ChildIdentifierFilter;

public class when_matching_a_composite_by_its_identifier_field : Specification
{
    [Theory]
    [InlineData(true, "id", "_id", "id")]
    [InlineData(true, "key", "key", null)]
    [InlineData(false, "id", "_id", null)]
    public void should_match_using_the_stored_field_and_any_legacy_alias(bool referenced, string authoredField, string storedField, string? legacyField)
    {
        var path = new PropertyPath($"[items].{authoredField}");
        var raw = new Dictionary<string, object?> { ["scope"] = "a", ["number"] = "42" };
        var stored = new BsonDocument { ["scope"] = "a", ["number"] = 42 };
        var converter = Substitute.For<IMongoDBConverter>();
        converter.IsReferencedChildPath(path).Returns(referenced);
        converter.ToStoredChildIdentifier(raw, path).Returns(stored);

        var rendered = ChildIdentifierFilter.Matching($"items.{storedField}", raw, converter, path)
            .Render(new RenderArgs<BsonDocument>(BsonDocumentSerializer.Instance, BsonSerializer.SerializerRegistry));

        var alternatives = legacyField is null ? new BsonArray { rendered } : rendered["$or"].AsBsonArray;
        var fields = alternatives.Select(filter => filter.AsBsonDocument).SelectMany(filter => filter.Elements).ToDictionary(element => element.Name, element => element.Value);
        var candidates = fields[$"items.{storedField}"]["$in"].AsBsonArray;
        candidates.ShouldContain(stored);
        candidates.ShouldContain(new BsonDocument { ["scope"] = "a", ["number"] = "42" });
        if (legacyField is null)
        {
            fields.Count.ShouldEqual(1);
        }
        else
        {
            alternatives.Count.ShouldEqual(2);
            fields.Count.ShouldEqual(2);
            fields[$"items.{legacyField}"]["$in"].ShouldEqual(candidates);
        }
    }
}
