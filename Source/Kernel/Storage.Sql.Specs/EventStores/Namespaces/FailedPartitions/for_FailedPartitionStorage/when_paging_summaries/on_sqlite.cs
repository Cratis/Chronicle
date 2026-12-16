// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Data.Sqlite;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.FailedPartitions.for_FailedPartitionStorage.when_paging_summaries;

public class on_sqlite : conformance, IDisposable
{
    readonly SqliteConnection _connection = given.a_failed_partition_storage.OpenDatabase();

    public void Dispose()
    {
        _connection.Dispose();
        GC.SuppressFinalize(this);
    }

    protected override NamespaceDbContext CreateContext() => given.a_failed_partition_storage.CreateContext(_connection.ConnectionString);
}
