// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;
using context = Cratis.Chronicle.MongoDB.Integration.Sinks.for_TextTimeContainers.when_a_declared_index_changes.context;

namespace Cratis.Chronicle.MongoDB.Integration.Sinks.for_TextTimeContainers;

/// <summary>
/// Pins what a join can hint when a model declares several indexes, and what happens when one of them is gone or was created under another name.
/// </summary>
/// <param name="context">The context.</param>
[Collection(MongoDBCollection.Name)]
public class when_a_declared_index_changes(context context) : MongoDBGiven<context>(context)
{
    public class context(ChronicleInProcessFixture fixture) : for_TextTimeContainers.given.a_text_container(fixture)
    {
        public const int IndexOptionsConflict = 85;
        const string AuthorAndTitle = "cratis_times_of_day_as_text_author_title";
        const string Publisher = "cratis_times_of_day_as_text_publisher";

        public int DocumentsReadByAuthor;
        public int DocumentsReadByPublisher;
        public Exception HintOnRemovedIndex;
        public long ChangedWithRemovedIndex;
        public IEnumerable<string> IndexesAfterRemoval;
        public long ChangedWithContainerIndex;
        public MongoCommandException SameKeyUnderReservedName;

        async Task Establish()
        {
            await CreateTextContainer();
            await Container().InsertManyAsync(
                Enumerable.Range(0, 100).Select(number => new BsonDocument
                {
                    { "_id", $"thing-{number}" },
                    { "author", $"author-{number % 10}" },
                    { "title", $"title-{number}" },
                    { "publisher", $"publisher-{number % 20}" },
                    { "genre", "any" }
                }),
                new InsertManyOptions { BypassDocumentValidation = true });
            await CreateIndex(new BsonDocument { { "author", 1 }, { "title", 1 } }, AuthorAndTitle);
            await CreateIndex(new BsonDocument("publisher", 1), Publisher);
            await CreateIndex(new BsonDocument("genre", 1), "chronicle_ix_genre");
        }

        async Task Because()
        {
            DocumentsReadByAuthor = await DocumentsRead(new BsonDocument("author", "author-1"), AuthorAndTitle);
            DocumentsReadByPublisher = await DocumentsRead(new BsonDocument("publisher", "publisher-1"), Publisher);

            await Container().Indexes.DropOneAsync(Publisher);
            HintOnRemovedIndex = await Catch.Exception(() => Join(Publisher));
            ChangedWithRemovedIndex = await Container().CountDocumentsAsync(new BsonDocument("name", "joined"));
            IndexesAfterRemoval = await IndexesOf(ContainerName);
            ChangedWithContainerIndex = (await Join(IndexName)).ModifiedCount;

            SameKeyUnderReservedName = await Catch.Exception(
                () => CreateIndex(new BsonDocument("genre", 1), "cratis_times_of_day_as_text_genre")) as MongoCommandException;
        }

        Task CreateIndex(BsonDocument keys, string name) =>
            Container().Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(keys, new CreateIndexOptions { Name = name }));

        Task<UpdateResult> Join(string hint) =>
            Container().UpdateManyAsync(
                new BsonDocument("publisher", "publisher-1"),
                new BsonDocument("$set", new BsonDocument("name", "joined")),
                new UpdateOptions { Hint = hint, BypassDocumentValidation = true });

        async Task<int> DocumentsRead(BsonDocument filter, string hint)
        {
            var update = new BsonDocument { { "q", filter }, { "u", new BsonDocument("$set", new BsonDocument("name", "explained")) }, { "multi", true }, { "hint", hint } };
            var explained = await _database.RunCommandAsync<BsonDocument>(new BsonDocument
            {
                { "explain", new BsonDocument { { "update", ContainerName }, { "updates", new BsonArray { update } }, { "bypassDocumentValidation", true } } },
                { "verbosity", "executionStats" }
            });
            return explained["executionStats"]["totalDocsExamined"].ToInt32();
        }
    }

    [Fact] void should_read_only_matches_through_the_index_that_starts_with_the_joined_property() => Context.DocumentsReadByAuthor.ShouldEqual(10);
    [Fact] void should_read_only_matches_through_another_index_for_another_join() => Context.DocumentsReadByPublisher.ShouldEqual(5);
    [Fact] void should_refuse_a_hint_on_a_removed_index() => Context.HintOnRemovedIndex.ShouldNotBeNull();
    [Fact] void should_change_nothing_through_a_removed_index() => Context.ChangedWithRemovedIndex.ShouldEqual(0);
    [Fact] void should_still_have_the_index_that_marks_the_container() => Context.IndexesAfterRemoval.ShouldContain(context.IndexName);
    [Fact] void should_join_through_the_container_index_instead() => Context.ChangedWithContainerIndex.ShouldEqual(5);
    [Fact] void should_refuse_the_reserved_name_for_a_key_that_has_an_index() => Context.SameKeyUnderReservedName.Code.ShouldEqual(context.IndexOptionsConflict);
}
