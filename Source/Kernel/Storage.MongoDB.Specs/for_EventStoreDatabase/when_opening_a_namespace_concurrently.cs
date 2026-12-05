// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Configuration;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_EventStoreDatabase;

public class when_opening_a_namespace_concurrently : given.all_dependencies
{
    static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);
    readonly TaskCompletionSource _opening = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _contending = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _releaseOpen = new(TaskCreationOptions.RunContinuationsAsynchronously);
    IMongoDBStorageConnections _connections;
    EventStoreDatabase _database;
    IEventStoreNamespaceDatabase[] _opened;

    void Establish()
    {
        var database = Substitute.For<IMongoDatabase>();
        _connections = Substitute.For<IMongoDBStorageConnections>();
        _connections.GetDatabase(StorageConnectionKind.Namespace, Arg.Any<string>(), "Ada", "Contoso").Returns(_ =>
        {
            if (!_opening.TrySetResult())
            {
                // A second open also proves the contender arrived; let the facts report the duplicate.
                _contending.TrySetResult();
            }

            _releaseOpen.Task.WaitAsync(_timeout).GetAwaiter().GetResult();
            return database;
        });
        _database = new EventStoreDatabase("Ada", _clientManager, _options, _storageOptions, _connections);
    }

    async Task Because()
    {
        var name = new SignalingNamespace(_contending);
        var first = OpenOnDedicatedThread(name);
        Task<IEventStoreNamespaceDatabase> second;
        try
        {
            await _opening.Task.WaitAsync(_timeout);
            second = OpenOnDedicatedThread(name);
            await _contending.Task.WaitAsync(_timeout);
        }
        finally
        {
            _releaseOpen.TrySetResult();
        }

        _opened = await Task.WhenAll(first, second).WaitAsync(_timeout);
    }

    [Fact] void should_open_the_namespace_only_once() => _connections.Received(1).GetDatabase(StorageConnectionKind.Namespace, Arg.Any<string>(), "Ada", "Contoso");
    [Fact] void should_share_the_namespace_handle() => ReferenceEquals(_opened[0], _opened[1]).ShouldBeTrue();

    Task<IEventStoreNamespaceDatabase> OpenOnDedicatedThread(EventStoreNamespaceName name) => Task.Factory.StartNew(
        () => _database.GetNamespaceDatabase(name),
        CancellationToken.None,
        TaskCreationOptions.LongRunning,
        TaskScheduler.Default);

    sealed record SignalingNamespace(TaskCompletionSource Contending) : EventStoreNamespaceName("Contoso")
    {
        public bool Equals(SignalingNamespace? other)
        {
            var matches = base.Equals(other);
            if (matches)
            {
                // The contender has reached the existing namespace entry while the first open is pending.
                Contending.TrySetResult();
            }

            return matches;
        }

        public override int GetHashCode() => base.GetHashCode();
    }
}
