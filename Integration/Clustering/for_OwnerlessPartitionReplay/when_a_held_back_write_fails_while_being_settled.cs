// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias KernelConcepts;

using Cratis.Chronicle.Integration.Clustering.for_OwnerlessPartitionReplay.given;
using Cratis.Chronicle.Reducers;
using MongoDB.Bson;
using MongoDB.Driver;
using context = Cratis.Chronicle.Integration.Clustering.for_OwnerlessPartitionReplay.when_a_held_back_write_fails_while_being_settled.context;
using KernelKey = KernelConcepts::Cratis.Chronicle.Concepts.Keys.Key;

namespace Cratis.Chronicle.Integration.Clustering.for_OwnerlessPartitionReplay;

[Collection(OwnerlessReplayCollection.Name)]
public class when_a_held_back_write_fails_while_being_settled(context _context)
    : IClassFixture<context>
{
    public class context(OwnerlessReplayFixture fixture) : IAsyncLifetime
    {
        const string Source = "held-behind-a-failing-write";
        const string Rejected = "rejected-by-the-collection";

        public bool GaveUpWithinItsBound { get; private set; }
        public bool Held { get; private set; }
        public bool Failed { get; private set; }

        public async ValueTask InitializeAsync()
        {
            KernelKey partition = Source;
            var eventStore = fixture.ClientEventStore;
            var reducer = eventStore.Reducers.GetHandlerFor<FailingWriteReducer>();
            await reducer.WaitTillActive(a_held_partition.Timeout);
            var last = await eventStore.EventLog.Append(Source, new OwnerlessEvent(1));
            await reducer.WaitTillReachesEventSequenceNumber(last.SequenceNumber, a_held_partition.Timeout);

            // Makes the server itself refuse one later write to the read model.
            await RejectWritesOfOneInstance();
            var sink = await a_held_partition.SinkOn<FailingWriteReducer>(fixture.SiloServices);
            await a_held_partition.BufferCount(sink, Rejected, 1, last.SequenceNumber.Value + 1);

            await a_held_partition.Hold<FailingWriteReducer>(fixture, partition, last.SequenceNumber.Value + 1);
            var observer = a_held_partition.Observer<FailingWriteReducer>(fixture);
            var started = DateTimeOffset.UtcNow;
            await observer.Ensure();
            await ReadinessWait.Until(() => Task.FromResult(fixture.HasLogged("OwnerlessReplayRepairFailed")), _ => _, a_held_partition.Timeout);

            // The bound of the repair is 20 seconds; the rest is room for activation and subscription recovery.
            GaveUpWithinItsBound = DateTimeOffset.UtcNow - started < TimeSpan.FromSeconds(30);
            Held = await a_held_partition.IsHeld<FailingWriteReducer>(fixture, partition);
            Failed = await observer.HasFailedPartitions();
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        async Task RejectWritesOfOneInstance()
        {
            var container = await a_held_partition.ContainerNameOf<FailingWriteReducer>(fixture.SiloServices);
            using var mongo = new MongoClient(fixture.MongoUrl);
            using var names = await mongo.ListDatabaseNamesAsync();
            var filter = new BsonDocument("name", container);
            foreach (var databaseName in await names.ToListAsync())
            {
                var database = mongo.GetDatabase(databaseName);
                using var collections = await database.ListCollectionNamesAsync(new ListCollectionNamesOptions { Filter = filter });
                foreach (var collection in await collections.ToListAsync())
                {
                    await database.RunCommandAsync<BsonDocument>(new BsonDocument
                    {
                        { "collMod", collection },
                        { "validator", new BsonDocument("_id", new BsonDocument("$ne", Rejected)) }
                    });
                }
            }
        }
    }

    [Fact] void should_give_up_within_its_bound() => _context.GaveUpWithinItsBound.ShouldBeTrue();
    [Fact] void should_keep_the_partition_held() => _context.Held.ShouldBeTrue();
    [Fact] void should_not_record_a_failure() => _context.Failed.ShouldBeFalse();
}
