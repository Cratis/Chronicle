// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;
using context = Cratis.Chronicle.MongoDB.Integration.Sinks.for_TextTimeContainers.when_joining.context;

namespace Cratis.Chronicle.MongoDB.Integration.Sinks.for_TextTimeContainers;

/// <summary>
/// Pins that a join changes every match once, and nothing at all in a container that holds dates, whatever its indexes are called.
/// </summary>
/// <param name="context">The context.</param>
[Collection(MongoDBCollection.Name)]
public class when_joining(context context) : MongoDBGiven<context>(context)
{
    public class context(ChronicleInProcessFixture fixture) : for_TextTimeContainers.given.a_text_container(fixture)
    {
        public const int Matches = 1200;
        const int Others = 300;
        const string DateContainer = "dates";

        public UpdateResult Result;
        public IEnumerable<int> CountsOfMatches;
        public IEnumerable<int> CountsOfOthers;
        public Exception WithMatchesInDates;
        public Exception WithoutMatchesInDates;
        public IEnumerable<int> CountsInDates;

        async Task Establish()
        {
            await CreateTextContainer();
            await Fill(ContainerName, "chronicle_ix_author");
            await Fill(DateContainer, $"{IndexName}_author");
        }

        async Task Because()
        {
            Result = await Join(ContainerName, "joined");
            CountsOfMatches = await CountsOf(ContainerName, "joined");
            CountsOfOthers = await CountsOf(ContainerName, "other");

            WithMatchesInDates = await Catch.Exception(() => Join(DateContainer, "joined"));
            WithoutMatchesInDates = await Catch.Exception(() => Join(DateContainer, "nobody"));
            CountsInDates = await CountsOf(DateContainer, "joined");
        }

        Task<UpdateResult> Join(string container, string author) =>
            new TextTimeSinkWrites().UpdateMany(
                Container(container),
                new BsonDocument("author", author),
                new BsonDocument("$inc", new BsonDocument("count", 1)),
                new UpdateOptions());

        async Task Fill(string container, string authorIndex)
        {
            await Container(container).InsertManyAsync(
                Enumerable.Range(0, Matches + Others).Select(number => new BsonDocument
                {
                    { "_id", $"thing-{number}" },
                    { "author", number < Matches ? "joined" : "other" },
                    { "count", 0 }
                }),
                new InsertManyOptions { BypassDocumentValidation = true });
            await Container(container).Indexes.CreateOneAsync(
                new CreateIndexModel<BsonDocument>(new BsonDocument("author", 1), new CreateIndexOptions { Name = authorIndex }));
        }

        async Task<IEnumerable<int>> CountsOf(string container, string author) =>
            (await DocumentsIn(container)).Where(_ => _["author"] == author).Select(_ => _["count"].AsInt32).Distinct().ToArray();
    }

    [Fact] void should_report_every_match() => Context.Result.ModifiedCount.ShouldEqual(context.Matches);
    [Fact] void should_change_every_match_once() => Context.CountsOfMatches.ShouldContainOnly(1);
    [Fact] void should_leave_the_other_documents_as_they_were() => Context.CountsOfOthers.ShouldContainOnly(0);
    [Fact] void should_be_refused_in_a_container_that_holds_dates() => TimeFormatRefusal.IsMissingHint(Context.WithMatchesInDates).ShouldBeTrue();
    [Fact] void should_be_refused_there_also_when_nothing_matches() => TimeFormatRefusal.IsMissingHint(Context.WithoutMatchesInDates).ShouldBeTrue();
    [Fact] void should_leave_the_documents_there_as_they_were() => Context.CountsInDates.ShouldContainOnly(0);
}
