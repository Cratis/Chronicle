// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_EventStoreDatabase;

public class when_opening_a_namespace_concurrently : given.all_dependencies
{
    static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);
    readonly TaskCompletionSource _opening = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly ManualResetEventSlim _releaseOpen = new();
    IMongoDBStorageConnections _connections;
    EventStoreDatabase _database;
    IEventStoreNamespaceDatabase[] _opened;

    void Establish()
    {
        var database = Substitute.For<IMongoDatabase>();
        _connections = Substitute.For<IMongoDBStorageConnections>();
        _connections.GetDatabase(StorageConnectionKind.Namespace, Arg.Any<string>(), "Ada", "Contoso").Returns(_ =>
        {
            _opening.TrySetResult();
            _releaseOpen.Wait(_timeout).ShouldBeTrue();
            return database;
        });
        _database = new EventStoreDatabase("Ada", _clientManager, _options, _storageOptions, _connections);
    }

    async Task Because()
    {
        var first = OpenOnDedicatedThread();
        var contender = new TaskCompletionSource<Thread>(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<IEventStoreNamespaceDatabase> second;
        try
        {
            await _opening.Task.WaitAsync(_timeout);
            second = OpenOnDedicatedThread(contender);
            var thread = await contender.Task.WaitAsync(_timeout);

            // Keep the first open in flight until the contender is blocked inside its call, not just scheduled.
            SpinWait.SpinUntil(() => thread.ThreadState.HasFlag(ThreadState.WaitSleepJoin), _timeout).ShouldBeTrue();
        }
        finally
        {
            _releaseOpen.Set();
        }

        _opened = await Task.WhenAll(first, second).WaitAsync(_timeout);
    }

    void Destroy() => _releaseOpen.Dispose();

    [Fact] void should_open_the_namespace_only_once() => _connections.Received(1).GetDatabase(StorageConnectionKind.Namespace, Arg.Any<string>(), "Ada", "Contoso");
    [Fact] void should_share_the_namespace_handle() => ReferenceEquals(_opened[0], _opened[1]).ShouldBeTrue();

    Task<IEventStoreNamespaceDatabase> OpenOnDedicatedThread(TaskCompletionSource<Thread>? caller = null) => Task.Factory.StartNew(
        () =>
        {
            caller?.SetResult(Thread.CurrentThread);
            return _database.GetNamespaceDatabase("Contoso");
        },
        CancellationToken.None,
        TaskCreationOptions.LongRunning,
        TaskScheduler.Default);
}
