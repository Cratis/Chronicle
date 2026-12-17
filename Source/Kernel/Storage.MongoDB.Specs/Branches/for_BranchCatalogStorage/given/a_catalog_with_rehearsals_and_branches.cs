// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Branches.for_BranchCatalogStorage.given;

public abstract class a_catalog_with_rehearsals_and_branches(MongoDBFixture fixture) : Specification
{
    protected static readonly DateTimeOffset _now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    protected BranchCatalogStorage _storage = default!;
    protected BranchDescriptor _staging = default!;
    protected BranchDescriptor _firstSimulation = default!;
    protected BranchDescriptor _discardedSimulation = default!;
    protected BranchDescriptor _otherBranch = default!;
    protected IMongoCollection<BsonDocument> _collection = default!;
    IMongoDatabase _database = default!;

    async Task Establish()
    {
        _database = new MongoClient(fixture.ConnectionString).GetDatabase(MongoDBSpecDatabaseNames.New());
        _collection = _database.GetCollection<BsonDocument>(WellKnownCollectionNames.Branches);
        _storage = new(_collection);
        var lease = new BranchLease(TimeSpan.FromHours(1), TimeSpan.FromHours(1));
        _staging = BranchDescriptor.ForRehearsal("Staging", true, _now);
        _firstSimulation = BranchDescriptor.ForBranch("Simulation", "run-1", BranchOrigin.Main, 10UL, ["what-if", "q3"], lease, _now);
        _discardedSimulation = BranchDescriptor.ForBranch("Simulation", "run-2", "Staging", 12UL, [], lease, _now) with { Status = BranchStatus.Discarded };
        _otherBranch = BranchDescriptor.ForBranch("Forecast", "run-1", BranchOrigin.Main, 10UL, [], lease, _now) with { Status = BranchStatus.Expired };

        await _storage.Save(_staging);
        await _storage.Save(_firstSimulation);
        await _storage.Save(_discardedSimulation);
        await _storage.Save(_otherBranch);
    }

    Task Destroy() => _database.Client.DropDatabaseAsync(_database.DatabaseNamespace.DatabaseName);
}
