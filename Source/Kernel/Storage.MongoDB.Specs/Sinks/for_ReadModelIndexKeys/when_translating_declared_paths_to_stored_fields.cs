// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ReadModelIndexKeys;

public class when_translating_declared_paths_to_stored_fields : Specification
{
    [Theory]
    [InlineData("items.id", "items._id", "chronicle_idx_items_id", "chronicle_idx_items__id")]
    [InlineData("Items.Id", "Items._id", "chronicle_idx_Items_Id", "chronicle_idx_Items__id")]
    [InlineData("items.ID", "items._id", "chronicle_idx_items_ID", "chronicle_idx_items__id")]
    [InlineData("id", "_id", "chronicle_idx_id", "chronicle_idx__id")]
    public void should_translate_each_id_segment(string declaredPath, string storedPath, string legacyName, string storedName)
    {
        var declared = new IndexDefinition(declaredPath);
        var stored = ReadModelIndexKeys.Stored(declared);
        ReadModelIndexKeys.IsTranslated(declared).ShouldBeTrue();
        ReadModelIndexKeys.For(stored).ShouldEqual(new BsonDocument(storedPath, 1));
        ReadModelIndexKeys.LegacyName(stored).ShouldEqual(storedName);
        ReadModelIndexKeys.LegacyName(declared).ShouldEqual(legacyName);
        ReadModelIndexKeys.Name(stored).ShouldNotEqual(storedName);
    }

    [Theory]
    [InlineData("customerId")]
    [InlineData("details.total")]
    public void should_leave_other_paths_unchanged(string path)
    {
        var declared = new IndexDefinition(path);
        var stored = ReadModelIndexKeys.Stored(declared);
        ReadModelIndexKeys.IsTranslated(declared).ShouldBeFalse();
        ReadModelIndexKeys.For(stored).ShouldEqual(ReadModelIndexKeys.For(declared));
        ReadModelIndexKeys.LegacyName(stored).ShouldEqual(ReadModelIndexKeys.LegacyName(declared));
    }

    [Fact]
    void should_keep_compound_key_order_and_direction_and_change_its_v2_name()
    {
        var declared = new IndexDefinition("items.id") { Properties = [new("items.id", true), new("items.name")] };
        var stored = ReadModelIndexKeys.Stored(declared);
        ReadModelIndexKeys.For(stored).ShouldEqual(new BsonDocument { ["items._id"] = -1, ["items.name"] = 1 });
        ReadModelIndexKeys.Name(stored).StartsWith("chronicle_idx_v2_", StringComparison.Ordinal).ShouldBeTrue();
        ReadModelIndexKeys.Name(stored).ShouldNotEqual(ReadModelIndexKeys.Name(declared));
    }
}
