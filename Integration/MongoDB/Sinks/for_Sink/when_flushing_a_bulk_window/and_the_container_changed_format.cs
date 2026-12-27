// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using context = Cratis.Chronicle.MongoDB.Integration.Sinks.for_Sink.when_flushing_a_bulk_window.and_the_container_changed_format.context;

namespace Cratis.Chronicle.MongoDB.Integration.Sinks.for_Sink.when_flushing_a_bulk_window;

[Collection(MongoDBCollection.Name)]
public class and_the_container_changed_format(context context) : MongoDBGiven<context>(context)
{
    public class context(ChronicleInProcessFixture fixture) : Sinks.given.sinks_over_one_container(fixture)
    {
        public IEnumerable<FailedPartition> Failures = [];
        public IEnumerable<BsonDocument> Documents = [];

        ISink _sink;

        async Task Establish()
        {
            _sink = CreateSink(TimeOfDayFormat.Date);
            await _sink.ApplyChanges(KeyOf("before"), ChangeAt(new(7, 0)), 1UL);
            await _sink.BeginBulk();
            await _sink.ApplyChanges(KeyOf("queued"), ChangeAt(new(8, 0)), 2UL);
            await ReplayWith(CreateSink(TimeOfDayFormat.Text), "replayed", new(9, 0));
        }

        async Task Because()
        {
            Failures = await _sink.EndBulk();
            Documents = await DocumentsIn();
        }
    }

    [Fact] void should_report_the_queued_partition_as_failed() => Context.Failures.Select(_ => _.EventSourceId.Value.ToString()).ShouldContainOnly("queued");
    [Fact] void should_leave_every_time_as_text() => Context.Documents.Select(_ => _["At"].BsonType).Distinct().ShouldContainOnly(BsonType.String);
}
