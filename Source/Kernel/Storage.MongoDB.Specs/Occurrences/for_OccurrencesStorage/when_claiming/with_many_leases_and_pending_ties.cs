// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.Occurrences;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Events;

namespace Cratis.Chronicle.Storage.MongoDB.Occurrences.for_OccurrencesStorage.when_claiming;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class with_many_leases_and_pending_ties(ReplicaSetMongoDBFixture fixture) : given.an_occurrence_storage(fixture)
{
    const int ExistingLeases = 150;
    readonly ConcurrentQueue<BsonDocument> _claimFilters = new();
    MongoClient _claimantClient;
    Occurrence[] _claimed;

    async Task Establish()
    {
        var leases = Enumerable.Range(0, ExistingLeases).Select(index => _occurrence with
        {
            Id = new($"lease-{index:D3}"),
            State = OccurrenceState.Leased,
            LeaseExpiry = _now.AddSeconds(index == 0 ? -1 : 1),
            RecordedAt = _now.AddSeconds(1)
        });
        var pending = Enumerable.Range(0, 160).Reverse().Select(index => _occurrence with { Id = new($"pending-{index:D3}") });
        await _database.GetCollection<BsonDocument>(WellKnownCollectionNames.Occurrences)
            .InsertManyAsync(leases.Concat(pending).Select(OccurrenceDocuments.From));

        _claimantClient = CreateClient(settings => settings.ClusterConfigurator = builder => builder.Subscribe<CommandStartedEvent>(command =>
        {
            if (command.CommandName != "find")
            {
                return;
            }

            if (command.Command["find"] == WellKnownCollectionNames.Occurrences && command.Command.Contains("txnNumber"))
            {
                _claimFilters.Enqueue(command.Command["filter"].DeepClone().AsBsonDocument);
            }
        }));
    }

    async Task Because()
    {
        var claimant = new OccurrencesStorage(_claimantClient.GetDatabase(_database.DatabaseNamespace.DatabaseName));
        _claimed = (await claimant.Claim(_trigger, "worker", _now, TimeSpan.FromMinutes(1), 3, ExistingLeases + 2)).ToArray();
    }

    void Destroy() => _claimantClient?.Dispose();

    [Fact] void should_claim_two_pending_and_reclaim_the_expired_lease() => _claimed.Select(occurrence => occurrence.Id.Value).SequenceEqual(["pending-000", "pending-001", "lease-000"]).ShouldBeTrue();

    [Fact]
    void should_not_send_lease_or_tie_ids_in_find_commands()
    {
        _claimFilters.ShouldNotBeEmpty();
        _claimFilters.All(filter => !NamesAnId(filter)).ShouldBeTrue();
    }

    static bool NamesAnId(BsonValue value) => value switch
    {
        BsonDocument document => document.Contains("_id") || document.Values.Any(NamesAnId),
        BsonArray array => array.Any(NamesAnId),
        _ => false
    };
}
