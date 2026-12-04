// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.Data.SqlClient;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_SqlReservedEventSequenceIds.given;

#pragma warning disable CA2100 // Specification SQL built from trusted constants.

/// <summary>
/// Resolves against a SQL Server database created with a given collation.
/// </summary>
/// <param name="fixture">The SQL Server fixture.</param>
/// <param name="collation">The collation of the database, or null for the server default.</param>
/// <param name="contained">Whether the database is partially contained.</param>
/// <param name="systemTableExists">Whether the system sequence table already exists.</param>
public abstract class a_sql_server_resolution(SqlServerFixture fixture, string? collation, bool contained, bool systemTableExists) : a_resolution
{
    string? _template;
    string? _connectionString;

    /// <inheritdoc/>
    protected override ReservedDestinationProvider Provider => ReservedDestinationProvider.SqlServer;

    /// <inheritdoc/>
    protected override async Task<DbConnection> OpenConnection()
    {
        var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        return connection;
    }

    static async Task Execute(string connectionString, string sql)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }

    async Task Establish()
    {
        _template = await fixture.CreateDatabase();
        var master = new SqlConnectionStringBuilder(_template) { InitialCatalog = "master", Pooling = false }.ConnectionString;
        var name = $"spec_{Guid.NewGuid():N}";
        if (contained)
        {
            await Execute(master, "EXEC sp_configure 'contained database authentication', 1; RECONFIGURE");
        }

        var create = $"CREATE DATABASE [{name}]";
        if (contained) create += " CONTAINMENT = PARTIAL";
        if (collation is not null) create += $" COLLATE {collation}";
        await Execute(master, create);
        _connectionString = new SqlConnectionStringBuilder(master) { InitialCatalog = name }.ConnectionString;
        if (systemTableExists)
        {
            await Execute(_connectionString, "CREATE TABLE [System] (Id int)");
        }
    }

    async Task Destroy()
    {
        if (_connectionString is not null) await fixture.DropDatabase(_connectionString);
        if (_template is not null) await fixture.DropDatabase(_template);
    }
}
