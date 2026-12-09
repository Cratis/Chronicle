// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.given;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_releasing_a_database_with_handed_out_collections;

public class and_sessions_were_obtained_from_its_client : mongodb_storage_connections
{
    IMongoDatabase _origin;
    IClientSessionHandle[] _sessions;
    IMongoClient[] _sessionClients;
    Exception?[] _startSessionErrors;
    Exception?[] _openDatabaseErrors;
    Exception?[] _transactionErrors;
    Exception?[] _abortErrors;
    IClientSessionHandle _native;

    void Establish()
    {
        var native = _native = Substitute.For<IClientSessionHandle>();
        native.IsInTransaction.Returns(true);
        native.Client.Returns(_client);
        native.Fork().Returns(native);
        native.WithTransaction(Arg.Any<Func<IClientSessionHandle, CancellationToken, IClientSessionHandle>>(), null, default)
            .Returns(call => call.Arg<Func<IClientSessionHandle, CancellationToken, IClientSessionHandle>>()(native, default));
        native.WithTransactionAsync(Arg.Any<Func<IClientSessionHandle, CancellationToken, Task<IClientSessionHandle>>>(), null, default)
            .Returns(call => call.Arg<Func<IClientSessionHandle, CancellationToken, Task<IClientSessionHandle>>>()(native, default));
        _client.StartSession().Returns(native);
        _client.StartSessionAsync().Returns(native);

        _origin = _connections.GetDatabase(StorageConnectionKind.Namespace, "orders+es+acme", "orders", "acme");
    }

    async Task EstablishSessions()
    {
        var client = _origin.Client;
        var session = StartSyncSession(client);
        _sessions = [
            session,
            await client.StartSessionAsync(),
            session.Fork(),
            session.WithTransaction((handle, _) => handle),
            await session.WithTransactionAsync((handle, _) => Task.FromResult(handle))
        ];
        _sessionClients = [.. _sessions.Select(_ => _.Client)];
    }

    async Task Because()
    {
        await EstablishSessions();
        _connections.Release(_origin);
        _startSessionErrors = [.. _sessionClients.Select(client => Catch.Exception(() => client.StartSession().Dispose()))];
        _openDatabaseErrors = [.. _sessionClients.Select(client => Catch.Exception(() => client.GetDatabase("orders+es+acme")))];
        _transactionErrors = [.. _sessions.Select(session => Catch.Exception(() => session.StartTransaction()))];
        _abortErrors = [.. _sessions.Select(session => Catch.Exception(() => AbortIfInTransaction(session).GetAwaiter().GetResult()))];
    }

    [Fact] void should_reject_starting_sessions_from_captured_clients() => Assert.All(_startSessionErrors, error => error.ShouldBeOfExactType<ObjectDisposedException>());
    [Fact] void should_reject_reopening_a_database_from_captured_clients() => Assert.All(_openDatabaseErrors, error => error.ShouldBeOfExactType<ObjectDisposedException>());
    [Fact] void should_reject_session_operations() => Assert.All(_transactionErrors, error => error.ShouldBeOfExactType<ObjectDisposedException>());
    [Fact] void should_still_allow_aborting_an_open_transaction() => Assert.All(_abortErrors, error => error.ShouldBeNull());
    [Fact] void should_abort_on_the_native_session() => _native.ReceivedWithAnyArgs(_sessions.Length).AbortTransactionAsync();

    static async Task AbortIfInTransaction(IClientSessionHandle session)
    {
        if (session.IsInTransaction) await session.AbortTransactionAsync();
    }

    static IClientSessionHandle StartSyncSession(IMongoClient client) => client.StartSession();

    void Destroy()
    {
        foreach (var session in _sessions) session.Dispose();
    }
}
