// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Cratis.Chronicle.Configuration;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.Connections.for_ResolvedIdentityInterceptor.when_opening_synchronously;

public class and_other_scope_values_contain_key_separators : Specification
{
    static readonly TimeSpan _deadline = TimeSpan.FromSeconds(5);
    readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<ResolvedConnection> _pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
    ResolvedIdentityInterceptor _first;
    ResolvedIdentityInterceptor _second;
    string? _secondUsername;

    void Establish()
    {
        var first = StorageConnectionRequests.For(WellKnownConnectionStorage.PostgreSql, ConnectionPurpose.Runtime, StorageConnectionKind.Namespace, "store|kind=namespace|namespace=tail", "end");
        var second = StorageConnectionRequests.For(WellKnownConnectionStorage.PostgreSql, ConnectionPurpose.Runtime, StorageConnectionKind.Namespace, "store", "tail|kind=namespace|namespace=end");
        var inner = Substitute.For<IConnectionResolver>();
        inner.Resolve(first).Returns(_ =>
        {
            _started.SetResult();
            return _pending.Task;
        });
        inner.Resolve(second).Returns(new ResolvedConnection(Identity: new(UserName: "second-user")));
        var resolver = new CachingConnectionResolver(inner, TimeSpan.Zero, TimeProvider.System);
        _first = new(resolver, first);
        _second = new(resolver, second);
    }

    async Task Because()
    {
        await using var firstConnection = new NpgsqlConnection("Host=postgres.example;Database=chronicle");
        await using var secondConnection = new NpgsqlConnection("Host=postgres.example;Database=chronicle");
        var firstOpen = _first.ConnectionOpeningAsync(firstConnection, null!, default).AsTask();
        try
        {
            await _started.Task.WaitAsync(_deadline);
            await Task.Run(() => _second.ConnectionOpening(secondConnection, null!, default)).WaitAsync(_deadline);
            _secondUsername = new NpgsqlConnectionStringBuilder(secondConnection.ConnectionString).Username;
        }
        finally
        {
            _pending.TrySetResult(new ResolvedConnection(Identity: new(UserName: "first-user")));
            await firstOpen.WaitAsync(_deadline);
        }
    }

    [Fact] void should_open_with_the_identity_for_its_own_scope() => _secondUsername.ShouldEqual("second-user");
}
