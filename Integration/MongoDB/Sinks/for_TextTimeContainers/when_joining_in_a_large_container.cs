// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using MongoDB.Bson;
using MongoDB.Driver;
using context = Cratis.Chronicle.MongoDB.Integration.Sinks.for_TextTimeContainers.when_joining_in_a_large_container.context;

namespace Cratis.Chronicle.MongoDB.Integration.Sinks.for_TextTimeContainers;

/// <summary>
/// Measures what the hint costs a join, which filters on a property other than the identifier.
/// </summary>
/// <param name="context">The context.</param>
[Collection(MongoDBCollection.Name)]
public class when_joining_in_a_large_container(context context) : MongoDBGiven<context>(context)
{
    public record Cost(string Name, int Keys, int Documents, double Milliseconds);

    public class context(ChronicleInProcessFixture fixture) : for_TextTimeContainers.given.a_text_container(fixture)
    {
        public const int NumberOfDocuments = 200_000;
        public const int NumberOfAuthors = 1_000;
        public const int Matches = NumberOfDocuments / NumberOfAuthors;
        public const string DateContainer = "dates";
        public const string DeclaredIndex = "declared_author";
        public const string ReservedJoinIndex = "cratis_times_of_day_as_text_author";

        public Cost DateWithoutIndex;
        public Cost DateWithDeclaredIndex;
        public Cost TextWithContainerHint;
        public Cost TextWithJoinHint;
        public MongoWriteException JoinHintInDateContainer;
        public long ChangedInDateContainer;

        static FilterDefinition<BsonDocument> Refused => new BsonDocument("name", "refused");

        async Task Establish()
        {
            await CreateTextContainer();
            await Fill(DateContainer);
            await Fill(ContainerName);
            await CreateAuthorIndex(ContainerName, ReservedJoinIndex);
        }

        async Task Because()
        {
            TextWithContainerHint = await Measure("text, hint on the container index", ContainerName, IndexName);
            TextWithJoinHint = await Measure("text, hint on a reserved join index", ContainerName, ReservedJoinIndex);
            DateWithoutIndex = await Measure("date, no index (today)", DateContainer, null);
            await CreateAuthorIndex(DateContainer, DeclaredIndex);
            DateWithDeclaredIndex = await Measure("date, declared index (today)", DateContainer, null);

            JoinHintInDateContainer = await Catch.Exception(() => Container(DateContainer).UpdateManyAsync(
                ByAuthor(1),
                SetName("refused"),
                new UpdateOptions { Hint = ReservedJoinIndex, BypassDocumentValidation = true })) as MongoWriteException;
            ChangedInDateContainer = await Container(DateContainer).CountDocumentsAsync(Refused);
        }

        static BsonDocument ByAuthor(int author) => new("author", $"author-{author}");

        static BsonDocument SetName(string name) => new("$set", new BsonDocument("name", name));

        Task CreateAuthorIndex(string container, string name) =>
            Container(container).Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(new BsonDocument("author", 1), new CreateIndexOptions { Name = name }));

        async Task Fill(string container)
        {
            var payload = new string('x', 1_000);
            foreach (var batch in Enumerable.Range(0, NumberOfDocuments).Chunk(10_000))
            {
                await Container(container).InsertManyAsync(
                    batch.Select(number => new BsonDocument
                    {
                        { "_id", $"thing-{number}" },
                        { "author", $"author-{number % NumberOfAuthors}" },
                        { "name", "before" },
                        { "payload", payload }
                    }),
                    new InsertManyOptions { BypassDocumentValidation = true, IsOrdered = false });
            }
        }

        async Task<Cost> Measure(string name, string container, string? hint)
        {
            var update = new BsonDocument { { "q", ByAuthor(0) }, { "u", SetName("explained") }, { "multi", true } };
            if (hint is not null)
            {
                update["hint"] = hint;
            }

            var explained = await _database.RunCommandAsync<BsonDocument>(new BsonDocument
            {
                { "explain", new BsonDocument { { "update", container }, { "updates", new BsonArray { update } }, { "bypassDocumentValidation", true } } },
                { "verbosity", "executionStats" }
            });
            var stats = explained["executionStats"].AsBsonDocument;

            var elapsed = new List<double>();
            var options = new UpdateOptions { BypassDocumentValidation = true };
            if (hint is not null)
            {
                options.Hint = hint;
            }

            // The first round warms the cache and is not counted.
            for (var round = 0; round < 6; round++)
            {
                var started = Stopwatch.GetTimestamp();
                await Container(container).UpdateManyAsync(ByAuthor(round), SetName($"{name} {round}"), options);
                if (round > 0)
                {
                    elapsed.Add(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
                }
            }

            return new(name, stats["totalKeysExamined"].ToInt32(), stats["totalDocsExamined"].ToInt32(), elapsed.Order().ElementAt(elapsed.Count / 2));
        }
    }

    [Fact]
    void should_report_the_costs()
    {
        foreach (var cost in new[] { Context.DateWithoutIndex, Context.DateWithDeclaredIndex, Context.TextWithContainerHint, Context.TextWithJoinHint })
        {
            TestContext.Current.TestOutputHelper!.WriteLine($"{cost.Name}: keys {cost.Keys}, documents {cost.Documents}, median {cost.Milliseconds:F1} ms");
        }
    }

    [Fact] void should_read_every_document_today_without_an_index() => Context.DateWithoutIndex.Documents.ShouldEqual(context.NumberOfDocuments);
    [Fact] void should_read_only_matches_today_with_a_declared_index() => Context.DateWithDeclaredIndex.Documents.ShouldEqual(context.Matches);
    [Fact] void should_read_every_document_with_the_container_hint() => Context.TextWithContainerHint.Documents.ShouldEqual(context.NumberOfDocuments);
    [Fact] void should_read_only_matches_with_the_join_hint() => Context.TextWithJoinHint.Documents.ShouldEqual(context.Matches);
    [Fact] void should_refuse_the_join_hint_in_a_date_container() => Context.JoinHintInDateContainer.ShouldNotBeNull();
    [Fact] void should_change_nothing_in_the_date_container() => Context.ChangedInDateContainer.ShouldEqual(0);
}
