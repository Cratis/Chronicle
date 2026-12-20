// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts.EventSequences;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Events;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage.given;

public abstract class a_receipt_writer_behind_an_open_transaction(ReplicaSetMongoDBFixture fixture) : a_receipt_storage(fixture)
{
    protected readonly TaskCompletionSource _conflicted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    protected readonly ManualResetEventSlim _release = new();
    protected IClientSessionHandle _blocker;
    protected EventSequenceStorage _writer;
    protected int _gateFirstFailure;
    protected int _receiptInserts;

    readonly ReplicaSetMongoDBFixture _fixture = fixture;
    MongoClient _writerClient;

    async Task Establish()
    {
        await _storage.EnsureIndexes();
        _blocker = await _collection.Database.Client.StartSessionAsync();
        _blocker.StartTransaction();
        var receipts = _collection.Database.GetCollection<BsonDocument>(WellKnownCollectionNames.EffectReceipts);
        await receipts.InsertOneAsync(_blocker, new BsonDocument("_id", _receiptId));

        var settings = MongoClientSettings.FromConnectionString(_fixture.ConnectionString);
        settings.ClusterConfigurator = builder =>
        {
            builder
                .Subscribe<CommandStartedEvent>(OnStarted)
                .Subscribe<CommandFailedEvent>(OnFailed);
        };
        _writerClient = new MongoClient(settings);
        var database = _writerClient.GetDatabase(_collection.Database.DatabaseNamespace.DatabaseName);
        var namespaceDatabase = Substitute.For<IEventStoreNamespaceDatabase>();
        namespaceDatabase.Client.Returns(_writerClient);
        namespaceDatabase.GetEventSequenceCollectionFor(Arg.Any<EventSequenceId>()).Returns(database.GetCollection<Event>("event-log"));

        _writer = new EventSequenceStorage(
            "test-store",
            "test-namespace",
            EventSequenceId.Log,
            namespaceDatabase,
            new EventConverter("test-store", "test-namespace", _eventTypesStorage, _identityStorage, _expandoObjectConverter),
            _eventTypesStorage,
            _identityStorage,
            _expandoObjectConverter,
            new JsonSerializerOptions(),
            Substitute.For<ILogger<EventSequenceStorage>>());
    }

    async Task Destroy()
    {
        _release.Set();
        try
        {
            if (_blocker is { IsInTransaction: true })
            {
                await _blocker.AbortTransactionAsync();
            }
        }
        finally
        {
            _blocker?.Dispose();
            _writerClient?.Dispose();
            _release.Dispose();
        }
    }

    void OnStarted(CommandStartedEvent command)
    {
        if (string.Equals(command.CommandName, "insert", StringComparison.Ordinal) &&
            string.Equals(command.Command["insert"].AsString, WellKnownCollectionNames.EffectReceipts, StringComparison.Ordinal))
        {
            Interlocked.Increment(ref _receiptInserts);
        }
    }

    void OnFailed(CommandFailedEvent command)
    {
        if (string.Equals(command.CommandName, "insert", StringComparison.Ordinal) &&
            Interlocked.Exchange(ref _gateFirstFailure, 0) == 1)
        {
            _conflicted.TrySetResult();
            _release.Wait(TimeSpan.FromSeconds(30));
        }
    }
}
