// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_TextTimeSinkWrites;

public class when_updating_many : given.a_text_time_container_collection
{
    void Establish()
    {
        var sparse = Index(TextTimeContainer.DeclaredIndexName("sparse"), "publisher");
        sparse["sparse"] = true;
        var collated = Index(TextTimeContainer.DeclaredIndexName("collated"), "genre");
        collated["collation"] = new BsonDocument("locale", "en");
        _indexes.AddRange(
        [
            Index(TextTimeContainer.DeclaredIndexName("a_wide"), "author", "title"),
            Index(TextTimeContainer.DeclaredIndexName("c_narrow"), "author"),
            Index(TextTimeContainer.DeclaredIndexName("b_narrow"), "author"),
            Index("chronicle_ix_ordinary", "title"),
            sparse,
            collated
        ]);
    }

    async Task Because()
    {
        await Join("author");
        await Join("title");
        await Join("publisher");
        await Join("genre");
    }

    [Fact] void should_hint_the_reserved_index_with_fewest_fields_then_name() => _sent[0].Hint.ShouldEqual(TextTimeContainer.DeclaredIndexName("b_narrow"));
    [Fact] void should_not_hint_an_index_under_an_ordinary_name() => _sent[1].Hint.ShouldEqual(TextTimeContainer.IndexName);
    [Fact] void should_not_hint_a_sparse_index() => _sent[2].Hint.ShouldEqual(TextTimeContainer.IndexName);
    [Fact] void should_not_hint_an_index_with_another_collation() => _sent[3].Hint.ShouldEqual(TextTimeContainer.IndexName);
    [Fact] void should_bypass_the_validator() => _sent.All(write => write.Bypass == true).ShouldBeTrue();
}
