// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using context = Cratis.Chronicle.MongoDB.Integration.Sinks.for_Sink.when_the_container_is_removed_while_its_format_is_known.and_it_is_written_twice.context;

namespace Cratis.Chronicle.MongoDB.Integration.Sinks.for_Sink.when_the_container_is_removed_while_its_format_is_known;

[Collection(MongoDBCollection.Name)]
public class and_it_is_written_twice(context context) : MongoDBGiven<context>(context)
{
    public class context(ChronicleInProcessFixture fixture) : Sinks.given.sinks_over_one_container(fixture)
    {
        public Exception? FirstError;
        public IEnumerable<FailedPartition> FirstFailures = [];
        public IEnumerable<BsonDocument> AfterFirst = [];
        public IEnumerable<BsonDocument> AfterSecond = [];

        ISink _sink;

        async Task Establish()
        {
            _sink = CreateSink(TimeOfDayFormat.Text);
            await _sink.ApplyChanges(KeyOf("before"), ChangeAt(new(8, 0)), 1UL);
            await _database.DropCollectionAsync(ContainerName);
        }

        async Task Because()
        {
            FirstError = await Catch.Exception(async () => FirstFailures = await _sink.ApplyChanges(KeyOf("first"), ChangeAt(new(9, 0)), 2UL));
            AfterFirst = await DocumentsIn();
            await _sink.ApplyChanges(KeyOf("second"), ChangeAt(new(10, 0)), 3UL);
            AfterSecond = await DocumentsIn();
        }
    }

    [Fact] void should_report_the_refused_write() => (Context.FirstError is not null || Context.FirstFailures.Any()).ShouldBeTrue();
    [Fact] void should_not_write_the_refused_document() => Context.AfterFirst.ShouldBeEmpty();
    [Fact] void should_write_a_date_into_the_recreated_container() => Context.AfterSecond.Single()["At"].BsonType.ShouldEqual(BsonType.DateTime);
}
