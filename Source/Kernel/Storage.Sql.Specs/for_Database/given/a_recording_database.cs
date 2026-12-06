// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.Sql.Cluster;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.UniqueConstraints;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Storage.Sql.for_Database.given;

internal sealed class a_recording_database(IServiceProvider services) : Database(
    services,
    Options.Create(new ChronicleOptions { Storage = new() { Type = StorageType.Sqlite, ConnectionDetails = "Data Source=unused.db" } }),
    Substitute.For<IEventSequenceMigrator>(),
    Substitute.For<IUniqueConstraintMigrator>(),
    Substitute.For<IReadModelMigrator>())
{
    internal static readonly InvalidOperationException Refused = new("No database connection is available in this specification.");

    internal List<(TimeSpan? Budget, CancellationToken Token)> Opens { get; } = [];

    internal override Task<DbContextScope<ClusterDbContext>> OpenClusterScope(TimeSpan? openBudget, CancellationToken cancellationToken)
    {
        Opens.Add((openBudget, cancellationToken));
        return Task.FromException<DbContextScope<ClusterDbContext>>(Refused);
    }
}
