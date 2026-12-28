// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database.given;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database;

public class and_an_admitted_transaction_is_being_aborted : a_namespace_with_a_paused_write
{
    IMongoDatabase _database;
    TaskCompletionSource _abort;
    int _dropsWhileTheTransactionIsOpen;
    int _abortsReachingTheSession;

    void Establish()
    {
        _abort = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _session.AbortTransactionAsync(Arg.Any<CancellationToken>()).Returns(_abort.Task);
        _database = _connections.GetDatabase(StorageConnectionKind.Namespace, DatabaseName, "orders", "acme");
    }

    async Task Because()
    {
        var scope = _database.Admit();
        using var session = await _database.Client.StartSessionAsync();
        var removal = _connections.Remove(_database);
        var abort = session.AbortTransactionAsync();
        _abortsReachingTheSession = CallsTo(_session, nameof(IClientSessionHandle.AbortTransactionAsync));
        _dropsWhileTheTransactionIsOpen = DropCalls;
        _abort.SetResult();
        await abort;
        scope.Dispose();
        await removal;
    }

    [Fact] void should_let_the_abort_reach_the_session() => _abortsReachingTheSession.ShouldEqual(1);
    [Fact] void should_not_drop_before_the_transaction_ends() => _dropsWhileTheTransactionIsOpen.ShouldEqual(0);
    [Fact] void should_drop_after_the_transaction_ends() => DropCalls.ShouldEqual(1);
}
