// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.Sql.Cluster;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.Connections.for_ResolvedIdentityInterceptor;

public class when_a_login_fails_and_a_raw_open_is_pending : Specification
{
    static readonly TimeSpan _deadline = TimeSpan.FromSeconds(5);
    readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<ResolvedConnection> _pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly ResolvedConnection _old = new(Identity: new(UserName: "old-user"));
    readonly ResolvedConnection _fresh = new(Identity: new(UserName: "fresh-user"));
    IStorageConnectionResolution _storageResolution;
    SqlConnectionResolution _sqlResolution;
    string? _beforeInvalidation;
    string? _afterInvalidation;

    void Establish()
    {
        var inner = Substitute.For<IConnectionResolver>();
        inner.Resolve(Arg.Any<ConnectionRequest>()).Returns(
            _ =>
            {
                _started.SetResult();
                return _pending.Task;
            },
            _ => Task.FromResult(_fresh));
        var factory = Substitute.For<IConnectionResolverFactory>();
        factory.Create(Arg.Any<ConnectionResolutionOptions>()).Returns(new CachingConnectionResolver(inner, TimeSpan.FromMinutes(1), TimeProvider.System));
        var storage = new Configuration.Storage { ConnectionResolution = new() { Connection = new() { Resolver = ConnectionResolverType.Custom } } };
        _storageResolution = new StorageConnectionResolution(WellKnownConnectionStorage.PostgreSql, storage.ConnectionResolution, factory);
        _sqlResolution = new(storage, _storageResolution);
    }

    async Task Because()
    {
        var oldOpen = OpenConnection();
        try
        {
            await _started.Task.WaitAsync(_deadline);
            await NotifyAuthenticationFailure();
            _afterInvalidation = await OpenConnection().WaitAsync(_deadline);
        }
        finally
        {
            _pending.TrySetResult(_old);
            _beforeInvalidation = await oldOpen.WaitAsync(_deadline);
        }
    }

    void Destroy() => _sqlResolution.Dispose();

    [Fact] void should_use_a_fresh_resolution_for_the_later_open() => _afterInvalidation.ShouldEqual(_fresh.Identity!.UserName);
    [Fact] void should_allow_the_original_open_to_finish_with_its_resolution() => _beforeInvalidation.ShouldEqual(_old.Identity!.UserName);

    async Task<string?> OpenConnection()
    {
        await using var connection = new NpgsqlConnection("Host=postgres.example;Database=chronicle");
        await _sqlResolution.PrepareRuntimeConnection(connection);
        return new NpgsqlConnectionStringBuilder(connection.ConnectionString).Username;
    }

    async Task NotifyAuthenticationFailure()
    {
        await using var connection = new NpgsqlConnection("Host=postgres.example;Database=chronicle");
        var interceptor = new ResolvedIdentityInterceptor(_storageResolution.Resolver, _sqlResolution.RequestFor(DatabaseIdentity.Cluster, ConnectionPurpose.Runtime));
        var failure = new PostgresException("Login failed", "FATAL", "FATAL", PostgresErrorCodes.InvalidPassword);
        var eventData = new ConnectionErrorEventData(null!, static (_, _) => string.Empty, connection, null, Guid.NewGuid(), failure, false, DateTimeOffset.UtcNow, TimeSpan.Zero);
        await interceptor.ConnectionFailedAsync(connection, eventData);
    }
}
