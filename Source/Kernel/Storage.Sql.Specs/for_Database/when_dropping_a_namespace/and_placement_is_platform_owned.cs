// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.Sql.Cluster;
using Cratis.Chronicle.Storage.Sql.Sinks;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_dropping_a_namespace;

[Collection(PostgreSqlCollection.Name)]
public class and_placement_is_platform_owned(PostgreSqlFixture fixture) : given.a_postgresql_database_with_connection_resolution(fixture)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_retain_the_database_and_report_no_chronicle_owned_data(bool usesConnectionString)
    {
        await using (var scope = await Database.Namespace(Store, Namespace)) { }
        var bound = await Binding(DatabaseKind.Namespace, Store, Namespace);
        var placed = $"{DatabaseName}_placed";
        await CreateLegacyDatabase(placed);
        var placement = usesConnectionString ? new ResolvedConnection(ConnectionString: ConnectionFor(placed)) : new ResolvedConnection(Database: placed);
        Resolver.Answer = request => request.Scope[StorageConnectionRequests.Kind] == "namespace" ? placement : ResolvedConnection.Unchanged;
        var database = ResolvingDatabase(options => options.Connection.UseCustom<given.RecordingConnectionResolver>());
        var checkpoint = NamespaceDropCheckpoint.For(Namespace);

        await database.DropNamespace(Store, checkpoint, NamespaceDropCheckpoint.StorageFor(checkpoint));

        (await database.NamespaceDatabaseExists(Store, Namespace)).ShouldBeFalse();
        var databases = await PhysicalDatabases();
        databases.ShouldContain(placed);
        databases.ShouldContain(bound);
    }
}
