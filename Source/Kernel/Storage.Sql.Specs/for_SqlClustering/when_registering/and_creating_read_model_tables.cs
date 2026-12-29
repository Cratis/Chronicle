// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Setup;
using Cratis.Chronicle.Storage.Sql.Cluster;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Cratis.Chronicle.Storage.Sql.for_Database.given;
using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Storage.Sql.for_SqlClustering.when_registering;

[Collection(PostgreSqlCollection.Name)]
public class and_creating_read_model_tables(PostgreSqlFixture fixture) : a_postgresql_database(fixture)
{
    [Fact]
    public async Task should_defer_release_resolution_until_creating_a_table_for_either_sink()
    {
        var options = new ChronicleOptions
        {
            Storage = new() { Type = StorageType.PostgreSql, ConnectionDetails = ConnectionString },
            Clustering = new() { Type = ClusteringType.Sql },
            Sinks = new() { Configurations = new Dictionary<string, SinkConfiguration> { ["reporting"] = new() { Type = "SQL", ConnectionDetails = ConnectionString } } }
        };
        var releases = Substitute.For<IClusterReleases>();
        releases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.PostgreSqlDateTimeKeys, 1)], Unpublished: 0, Omitted: 0));
        var canReadReleases = false;
        using var host = Host.CreateDefaultBuilder()
            .UseDefaultServiceProvider(settings => settings.ValidateOnBuild = false)
            .UseOrleans(silo =>
            {
                silo.AddChronicleToSilo(chronicle => chronicle.WithSql(options));
                silo.Services.AddSingleton(Options.Create(options));
                silo.Services.AddSingleton<IClusterReleases>(_ => canReadReleases
                    ? releases
                    : throw new InvalidOperationException("Membership must be resolved without reading cluster releases."));
            })
            .Build();

        host.Services.GetRequiredService<IMembershipTable>().ShouldBeOfExactType<SqlMembershipTable>();
        var primary = host.Services.GetRequiredService<IDatabase>();
        var (named, _) = new NamedSinkDatabases(host.Services).Get("reporting");
        canReadReleases = true;

        (await DateTimeColumnType(primary, "primary_keys")).ShouldEqual("timestamp with time zone");
        (await DateTimeColumnType(named, "named_keys")).ShouldEqual("timestamp with time zone");
    }

    async Task<object?> DateTimeColumnType(IDatabase database, string table)
    {
        ProjectedColumn[] columns =
        [
            new("id", typeof(DateTime), true, false, false, false),
            new(WellKnownProperties.ReadModelInstanceInitialized, typeof(bool), false, false, false, false)
        ];
        await using var scope = await database.ReadModelTable(Store, Namespace, table, columns);
        await scope.DbContext.Database.OpenConnectionAsync();
        await using var command = scope.DbContext.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT data_type FROM information_schema.columns WHERE table_schema = current_schema() AND table_name = @table AND column_name = 'id'";
        command.AddName("table", table);
        return await command.ExecuteScalarAsync();
    }
}
