// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database.given;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database;

public class and_an_admitted_transaction_has_not_ended : a_namespace_with_a_paused_write
{
    IMongoDatabase _database;
    TaskCompletionSource _commit;
    int _dropsWhileTheTransactionIsOpen;
    int _commitsReachingTheSession;

    void Establish()
    {
        _commit = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _session.CommitTransactionAsync(Arg.Any<CancellationToken>()).Returns(_commit.Task);
        _database = _connections.GetDatabase(StorageConnectionKind.Namespace, DatabaseName, "orders", "acme");
    }

    async Task Because()
    {
        var scope = _database.Admit();
        using var session = await _database.Client.StartSessionAsync();
        var removal = _connections.Remove(_database);
        var commit = session.CommitTransactionAsync();
        _commitsReachingTheSession = CallsTo(_session, nameof(IClientSessionHandle.CommitTransactionAsync));
        _dropsWhileTheTransactionIsOpen = DropCalls;
        _commit.SetResult();
        await commit;
        scope.Dispose();
        await removal;
    }

    [Fact] void should_let_the_commit_reach_the_session() => _commitsReachingTheSession.ShouldEqual(1);
    [Fact] void should_not_drop_before_the_transaction_ends() => _dropsWhileTheTransactionIsOpen.ShouldEqual(0);
    [Fact] void should_drop_after_the_transaction_ends() => DropCalls.ShouldEqual(1);
}
