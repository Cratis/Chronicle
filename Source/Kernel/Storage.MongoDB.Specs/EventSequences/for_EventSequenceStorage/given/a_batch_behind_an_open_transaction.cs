// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;
using MongoDB.Driver.Core.Events;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage.given;

/// <summary>
/// Another transaction holds a document the batch needs, so MongoDB aborts the batch until that transaction ends.
/// </summary>
/// <param name="fixture">The replica set.</param>
public abstract class a_batch_behind_an_open_transaction(ReplicaSetMongoDBFixture fixture) : a_storage_with_schedules(fixture)
{
    protected IClientSessionHandle _blocker;
    protected int _conflicts;

    async Task Establish()
    {
        await _storage.EnsureIndexes();
        await _schedules.EnsureIndexesCreated();
        _blocker = await _collection.Database.Client.StartSessionAsync();
        _blocker.StartTransaction();
    }

    async Task Destroy()
    {
        if (_blocker is { IsInTransaction: true })
        {
            await _blocker.AbortTransactionAsync();
        }

        _blocker?.Dispose();
    }

    protected override void ConfigureClient(MongoClientSettings settings) =>
        settings.ClusterConfigurator = builder => builder.Subscribe<CommandFailedEvent>(OnFailed);

    protected virtual void OnFirstConflict()
    {
    }

    void OnFailed(CommandFailedEvent command)
    {
        if (string.Equals(command.CommandName, "insert", StringComparison.Ordinal) && Interlocked.Increment(ref _conflicts) == 1)
        {
            OnFirstConflict();
        }
    }
}
