// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;
using context = Cratis.Chronicle.MongoDB.Integration.Sinks.for_TextTimeContainers.when_joining_in_a_large_container.context;

namespace Cratis.Chronicle.MongoDB.Integration.Sinks.for_TextTimeContainers;

/// <summary>
/// Measures what a join costs in a container that holds text, where it finds the matches before it updates them, against one update in a container that holds dates.
/// </summary>
/// <param name="context">The context.</param>
[Collection(MongoDBCollection.Name)]
public class when_joining_in_a_large_container(context context) : MongoDBGiven<context>(context)
{
    public record Cost(string Name, long Changed, double Milliseconds);

    public class context(ChronicleInProcessFixture fixture) : for_TextTimeContainers.given.a_text_container(fixture)
    {
        public const int NumberOfDocuments = 200_000;
        public const int NumberOfAuthors = 1_000;
        public const int Matches = NumberOfDocuments / NumberOfAuthors;
        public const string DateContainer = "dates";
        public const string DeclaredIndex = "declared_author";

        public Cost DateWithoutIndex;
        public Cost DateWithDeclaredIndex;
        public Cost TextWithoutIndex;
        public Cost TextWithDeclaredIndex;

        async Task Establish()
        {
            await CreateTextContainer();
            await Fill(DateContainer);
            await Fill(ContainerName);
        }

        async Task Because()
        {
            DateWithoutIndex = await Measure("date, no index", DateContainer, JoinInDates);
            TextWithoutIndex = await Measure("text, no index", ContainerName, JoinInText);
            await CreateAuthorIndex(DateContainer);
            await CreateAuthorIndex(ContainerName);
            DateWithDeclaredIndex = await Measure("date, declared index", DateContainer, JoinInDates);
            TextWithDeclaredIndex = await Measure("text, declared index", ContainerName, JoinInText);
        }

        static Task<UpdateResult> JoinInDates(IMongoCollection<BsonDocument> collection, BsonDocument filter, BsonDocument update) =>
            collection.UpdateManyAsync(filter, update);

        static Task<UpdateResult> JoinInText(IMongoCollection<BsonDocument> collection, BsonDocument filter, BsonDocument update) =>
            new TextTimeSinkWrites().UpdateMany(collection, filter, update, new UpdateOptions());

        static BsonDocument ByAuthor(int author) => new("author", $"author-{author}");

        static BsonDocument SetNameTo(string name) => new("$set", new BsonDocument("name", name));

        Task CreateAuthorIndex(string container) =>
            Container(container).Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(new BsonDocument("author", 1), new CreateIndexOptions { Name = DeclaredIndex }));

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

        async Task<Cost> Measure(string name, string container, Func<IMongoCollection<BsonDocument>, BsonDocument, BsonDocument, Task<UpdateResult>> join)
        {
            var changed = 0L;
            var elapsed = new List<double>();

            // The first round warms the cache and is not counted.
            for (var round = 0; round < 6; round++)
            {
                var started = Stopwatch.GetTimestamp();
                var result = await join(Container(container), ByAuthor(round), SetNameTo($"{name} {round}"));
                changed = result.ModifiedCount;
                if (round > 0)
                {
                    elapsed.Add(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
                }
            }

            return new(name, changed, elapsed.Order().ElementAt(elapsed.Count / 2));
        }
    }

    [Fact]
    void should_report_the_costs()
    {
        foreach (var cost in new[] { Context.DateWithoutIndex, Context.TextWithoutIndex, Context.DateWithDeclaredIndex, Context.TextWithDeclaredIndex })
        {
            TestContext.Current.TestOutputHelper!.WriteLine($"{cost.Name}: changed {cost.Changed}, median {cost.Milliseconds:F1} ms");
        }
    }

    [Fact] void should_change_every_match_without_an_index() => Context.TextWithoutIndex.Changed.ShouldEqual(context.Matches);
    [Fact] void should_change_every_match_with_a_declared_index() => Context.TextWithDeclaredIndex.Changed.ShouldEqual(context.Matches);
}
