// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.ScheduledAppends;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.ScheduledAppends.for_ScheduledAppendsStorage.given;

public abstract class a_scheduled_appends_storage(ReplicaSetMongoDBFixture fixture) : Specification
{
    protected static readonly DateTimeOffset _now = DateTimeOffset.UnixEpoch.AddDays(100);
    protected IMongoDatabase _database;
    IMongoClient _client;

    protected ScheduledAppendsStorage NewStorage() => new(_database);

    protected static ScheduledAppend Schedule(string key = "trial:1", string fingerprint = "a", DateTimeOffset? due = default) =>
        new("log", key, 0, "vessel-1", "trial-ended+1", due ?? _now, "{\"event\":1}", fingerprint, ScheduledAppendState.Pending, _now);

    void Establish()
    {
        _client = new MongoClient(fixture.ConnectionString);
        _database = _client.GetDatabase(MongoDBSpecDatabaseNames.New());
    }

    void Destroy() => _client.Dispose();
}
