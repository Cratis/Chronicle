// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore.Concepts;
using Cratis.Chronicle.Concepts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.FailedPartitions.for_FailedPartitionStorage.given;

/// <summary>
/// Sets up failed-partition storage backed by a shared in-memory SQLite database.
/// </summary>
public class a_failed_partition_storage : Specification, IDisposable
{
    protected static readonly EventStoreName _eventStore = "test-store";
    protected static readonly EventStoreNamespaceName _namespace = "test-namespace";
    protected SqliteConnection _connection;
    string _connectionString;
    protected IDatabase _database;
    protected FailedPartitionStorage _storage;

    void Establish()
    {
        _connection = OpenDatabase();
        _connectionString = _connection.ConnectionString;

        _database = Substitute.For<IDatabase>();
        _database.LiveQueryPollingInterval.Returns(TimeSpan.FromMilliseconds(10));
        _database.Namespace(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>())
            .Returns(_ => new DbContextScope<NamespaceDbContext>(CreateContext(), () => { }));

        _storage = new FailedPartitionStorage(_eventStore, _namespace, _database);
    }

    internal static SqliteConnection OpenDatabase()
    {
        // Keep a named in-memory database alive while each context uses its own connection.
        // Sharing one connection between the live query's polling context and Save() races EF operations.
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = $"failed-partitions-{Guid.NewGuid():N}",
            Mode = SqliteOpenMode.Memory,
            Cache = SqliteCacheMode.Shared
        }.ToString();
        var connection = new SqliteConnection(connectionString);
        connection.Open();
        using var context = CreateContext(connectionString);
        context.Database.EnsureCreated();
        return connection;
    }

    protected NamespaceDbContext CreateContext(params IInterceptor[] interceptors) => CreateContext(_connectionString, interceptors);

    internal static NamespaceDbContext CreateContext(string connectionString, params IInterceptor[] interceptors)
    {
        var options = new DbContextOptionsBuilder<NamespaceDbContext>()
            .UseSqlite(connectionString)
            .AddConceptAsSupport().WithoutServiceProviderCaching()
            .AddInterceptors(interceptors)
            .Options;

        return new NamespaceDbContext(options);
    }

    public void Dispose()
    {
        _connection.Dispose();
        GC.SuppressFinalize(this);
    }
}
