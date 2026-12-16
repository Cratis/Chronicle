// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.FailedPartitions.for_FailedPartitionStorage.when_paging_summaries;

[Collection(PostgreSqlCollection.Name)]
public class on_postgresql(PostgreSqlFixture fixture) : conformance
{
    string _connectionString;

    async Task Establish() => _connectionString = await fixture.CreateMigratedDatabase<NamespaceDbContext>();

    Task Destroy() => _connectionString is null ? Task.CompletedTask : fixture.DropDatabase(_connectionString);

    protected override NamespaceDbContext CreateContext() => new(SpecDbContextOptions.Kernel<NamespaceDbContext>(_connectionString));
}
