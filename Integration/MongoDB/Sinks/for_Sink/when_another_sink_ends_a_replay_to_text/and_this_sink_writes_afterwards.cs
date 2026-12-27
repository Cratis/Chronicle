// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using context = Cratis.Chronicle.MongoDB.Integration.Sinks.for_Sink.when_another_sink_ends_a_replay_to_text.and_this_sink_writes_afterwards.context;

namespace Cratis.Chronicle.MongoDB.Integration.Sinks.for_Sink.when_another_sink_ends_a_replay_to_text;

[Collection(MongoDBCollection.Name)]
public class and_this_sink_writes_afterwards(context context) : MongoDBGiven<context>(context)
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
            _sink = CreateSink(TimeOfDayFormat.Date);
            await _sink.ApplyChanges(KeyOf("before"), ChangeAt(new(8, 0)), 1UL);
            await ReplayWith(CreateSink(TimeOfDayFormat.Text), "replayed", new(9, 0));
        }

        async Task Because()
        {
            FirstError = await Catch.Exception(async () => FirstFailures = await _sink.ApplyChanges(KeyOf("first"), ChangeAt(new(10, 0)), 20UL));
            AfterFirst = await DocumentsIn();
            await _sink.ApplyChanges(KeyOf("second"), ChangeAt(new(11, 0)), 21UL);
            AfterSecond = await DocumentsIn();
        }
    }

    [Fact] void should_report_the_refused_write() => (Context.FirstError is not null || Context.FirstFailures.Any()).ShouldBeTrue();
    [Fact] void should_not_write_the_refused_document() => Context.AfterFirst.Any(_ => _["_id"] == "first").ShouldBeFalse();
    [Fact] void should_write_the_next_time_as_text() => Context.AfterSecond.Single(_ => _["_id"] == "second")["At"].BsonType.ShouldEqual(BsonType.String);
}
