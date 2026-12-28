// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Reducers;
using Cratis.Chronicle.Observation.Reducers.Clients;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_a_queued_reducer_write_has_failed;

[Collection(MongoDBCollection.Name)]
public class and_the_partition_is_in_the_next_page(MongoDBFixture fixture) : given.a_reducer_that_keeps_a_history(fixture)
{
    readonly List<string> _givenToTheClient = [];
    ReducerPageOutcome _outcome = default!;

    async Task Establish()
    {
        await Reduce(EventAt("p", 1UL));
        await Reduce(EventAt("r", 2UL));
        await RejectHistory("1,10");
        await _pipeline.BeginBulk();
        await _pipeline.ReducePage([ContextAt("p", 10UL), ContextAt("r", 11UL)], ReducePage, createNotification: false);
        await DrainWith(EventAt("q", 12UL), "q");
        _givenToTheClient.Clear();
    }

    async Task Because()
    {
        _outcome = await _pipeline.ReducePage([ContextAt("p", 13UL), ContextAt("r", 14UL)], ReducePage, createNotification: false);
        await _pipeline.EndBulk();
        await ValidateWith(new BsonDocument());
        await Reduce(EventAt("p", 10UL));
        await Reduce(EventAt("p", 13UL));
    }

    [Fact] void should_only_give_the_other_partition_to_the_client() => _givenToTheClient.ShouldContainOnly(["r"]);
    [Fact] void should_report_the_partition_from_the_rejected_event() => _outcome.FailedPartitions.Single().EventSequenceNumber.Value.ShouldEqual(10UL);
    [Fact] async Task should_store_every_event_of_the_partition_after_the_retry() => (await HistoryOf("p")).ShouldEqual("1,10,13");
    [Fact] async Task should_store_every_event_of_the_other_partition() => (await HistoryOf("r")).ShouldEqual("2,11,14");

    Task<IReadOnlyDictionary<Key, ReducerSubscriberResult>> ReducePage(IReadOnlyList<ReducerPagePartition> partitions)
    {
        _givenToTheClient.AddRange(partitions.Select(partition => partition.Key.Value.ToString()!));
        return Task.FromResult<IReadOnlyDictionary<Key, ReducerSubscriberResult>>(
            partitions.ToDictionary(partition => partition.Key, partition => Fold(partition.Events, partition.InitialState)));
    }
}
