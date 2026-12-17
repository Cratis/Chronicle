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
    [InlineData(true, "id", "_id", false)]
    [InlineData(true, "id", "_id", true)]
    [InlineData(true, "key", "key", true)]
    [InlineData(false, "id", "_id", true)]
    public void should_match_using_the_stored_field_and_any_legacy_alias(bool referenced, string authoredField, string storedField, bool atRoot)
    {
        var path = new PropertyPath($"[items].{authoredField}");
        var usesLegacyAlias = referenced && authoredField != storedField;
        var raw = new Dictionary<string, object?> { ["tenant"] = "t", ["id"] = "a" };
        var stored = new BsonDocument { ["_id"] = "a", ["tenant"] = "t" };
        var converter = Substitute.For<IMongoDBConverter>();
        converter.IsReferencedChildPath(path).Returns(referenced);
        converter.ToStoredChildIdentifier(raw, path).Returns(stored);

        var filter = atRoot
            ? ChildIdentifierFilter.MatchingInRoot($"items.{storedField}", raw, converter, path)
            : ChildIdentifierFilter.Matching(storedField, raw, converter, path);
        var rendered = filter.Render(new RenderArgs<BsonDocument>(BsonDocumentSerializer.Instance, BsonSerializer.SerializerRegistry));

        if (!usesLegacyAlias)
        {
            rendered.ElementCount.ShouldEqual(1);
            rendered[$"items.{storedField}"]["$in"].AsBsonArray.ShouldContain(stored);
            return;
        }

        var predicate = atRoot ? rendered["items"]["$elemMatch"] : rendered;
        var alternatives = predicate["$or"].AsBsonArray;
        var storedMatch = alternatives.Single(alternative => !alternative.AsBsonDocument.Contains(authoredField));
        var legacy = alternatives.Single(alternative => alternative.AsBsonDocument.Contains(authoredField));
        alternatives.Count.ShouldEqual(2);
        storedMatch[storedField]["$in"].AsBsonArray.ShouldContain(stored);
        legacy[storedField].ShouldEqual(new BsonDocument("$exists", false));
        legacy[authoredField]["$in"].AsBsonArray.ShouldContain(new BsonDocument { ["id"] = "a", ["tenant"] = "t" });
    }
}
