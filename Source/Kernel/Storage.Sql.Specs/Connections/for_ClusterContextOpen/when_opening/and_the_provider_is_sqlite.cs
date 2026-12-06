// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data;
using Cratis.Arc.EntityFrameworkCore.Concepts;
using Cratis.Chronicle.Storage.Sql.Cluster;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Connections.for_ClusterContextOpen.when_opening;

public class and_the_provider_is_sqlite : Specification
{
    DbContextOptions<ClusterDbContext> _options;
    ConnectionState _state;

    void Establish() => _options = new DbContextOptionsBuilder<ClusterDbContext>()
        .UseSqlite("Data Source=:memory:")
        .AddConceptAsSupport()
        .WithoutServiceProviderCaching()
        .Options;

    async Task Because()
    {
        await using var context = new ClusterDbContext(_options);
        await ClusterContextOpen.Open(context, SqlConnectionOpenRetry.Budget);
        _state = context.Database.GetDbConnection().State;
    }

    [Fact] void should_leave_the_connection_closed() => _state.ShouldEqual(ConnectionState.Closed);
}
