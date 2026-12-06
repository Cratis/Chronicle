// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Arc.EntityFrameworkCore.Concepts;
using Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.given;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Orleans.Configuration;

namespace Cratis.Chronicle.Storage.Sql.Cluster.for_SqlMembershipTable;

public class when_reading_with_a_failing_open : Specification
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_surface_the_provider_failure_after_one_open(bool readSingleRow)
    {
        var failure = a_sql_server_error.WithNumbers(-2);
        var interceptor = new an_intercepted_open(_ => throw failure);
        var options = new DbContextOptionsBuilder<ClusterDbContext>()
            .UseSqlServer("Server=unused;Database=chronicle")
            .AddConceptAsSupport()
            .AddInterceptors(interceptor)
            .WithoutServiceProviderCaching()
            .Options;
        var database = Substitute.For<IDatabase>();
        database.Cluster().Returns(_ => Task.FromResult(new DbContextScope<ClusterDbContext>(new ClusterDbContext(options), () => { })));
        var table = new SqlMembershipTable(database, Options.Create(new ClusterOptions { ClusterId = "sql-server-spec" }));
        var address = SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11111), 1);

        var read = readSingleRow ? table.ReadRow(address) : table.ReadAll();
        read.IsFaulted.ShouldBeTrue();
        var error = await Catch.Exception(() => read);
        while (error is not null and not SqlException)
        {
            error = error.InnerException;
        }

        (error is SqlException { Number: -2 }).ShouldBeTrue();
        interceptor.Attempts.ShouldEqual(1);
    }
}
