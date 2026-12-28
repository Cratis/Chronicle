// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_a_queued_reducer_write_has_failed;

[Collection(MongoDBCollection.Name)]
public class and_the_partition_folds_the_next_event(MongoDBFixture fixture) : given.a_reducer_that_keeps_a_history(fixture)
{
    async Task Establish()
    {
        await Deliver(EventAt("p", 1UL), Reduce);
        await RejectHistory("1,10");
        await _pipeline.BeginBulk();
        await Deliver(EventAt("p", 10UL), Reduce);
    }

    async Task Because()
    {
        await DrainWith(EventAt("q", 13UL), "q");
        await Deliver(EventAt("p", 11UL), Reduce);
        Record(await _pipeline.EndBulk());
        await ValidateWith(new BsonDocument());
        await RetryReportedPartitions();
    }

    [Fact] async Task should_store_every_event_in_fold_order() => (await HistoryOf("p")).ShouldEqual("1,10,11");
    [Fact] void should_succeed_on_retry() => RetryFailures.ShouldBeEmpty();
}
