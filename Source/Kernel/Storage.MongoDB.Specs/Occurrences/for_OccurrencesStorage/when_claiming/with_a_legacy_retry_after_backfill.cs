// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.Occurrences;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Events;

namespace Cratis.Chronicle.Storage.MongoDB.Occurrences.for_OccurrencesStorage.when_claiming;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class with_a_legacy_retry_after_backfill(ReplicaSetMongoDBFixture fixture) : given.an_occurrence_storage(fixture)
{
    readonly TaskCompletionSource _beforeSnapshot = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _resume = new(TaskCreationOptions.RunContinuationsAsynchronously);
    IMongoCollection<BsonDocument> _documents;
    Occurrence _claimed;
    BsonValue _claimOrder;
    MongoClient _claimantClient;

    async Task Establish()
    {
        _documents = _database.GetCollection<BsonDocument>(WellKnownCollectionNames.Occurrences);
        await _storage.Record(_occurrence with { State = OccurrenceState.Quarantined });
        await _documents.UpdateOneAsync(ById(), Builders<BsonDocument>.Update.Unset("claimOrder"));

        _claimantClient = CreateClient(settings => settings.ClusterConfigurator = builder => builder.Subscribe<CommandStartedEvent>(command =>
        {
            // Park the first statement of the claim transaction after backfill, before the snapshot is taken.
            if (command.Command.TryGetValue("startTransaction", out var startsTransaction) && startsTransaction.ToBoolean())
            {
                _beforeSnapshot.TrySetResult();
                _resume.Task.WaitAsync(TimeSpan.FromSeconds(15)).GetAwaiter().GetResult();
            }
        }));
    }

    async Task Because()
    {
        var claimant = new OccurrencesStorage(_claimantClient.GetDatabase(_database.DatabaseNamespace.DatabaseName));
        var claim = Task.Run(() => claimant.Claim(_trigger, "worker", _now, TimeSpan.FromMinutes(1), 1, 1));
        try
        {
            await _beforeSnapshot.Task.WaitAsync(TimeSpan.FromSeconds(15));
            (await _storage.RetryQuarantined(_occurrence.Id)).ShouldBeTrue();
            await _storage.Record(_occurrence with { Id = new(Guid.NewGuid().ToString("N")), RecordedAt = _now.AddSeconds(1) });
        }
        finally
        {
            _resume.TrySetResult();
            _claimed = (await claim).Single();
        }

        _claimOrder = (await _documents.Find(ById()).SingleAsync()).GetValue("claimOrder", BsonNull.Value);
    }

    void Destroy() => _claimantClient?.Dispose();

    [Fact] void should_claim_the_earlier_retry() => _claimed.Id.ShouldEqual(_occurrence.Id);
    [Fact] void should_persist_the_order_for_the_next_claim() => _claimOrder.ShouldEqual(new BsonInt64(_occurrence.RecordedAt.UtcTicks));

    FilterDefinition<BsonDocument> ById() => Builders<BsonDocument>.Filter.Eq("_id", _occurrence.Id.Value);
}
