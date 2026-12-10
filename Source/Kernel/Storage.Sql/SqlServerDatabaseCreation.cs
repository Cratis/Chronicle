// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;
using Cratis.Chronicle.Storage.Sql.Connections;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Storage.Sql;

/// <summary>
/// Creates databases whose valid sysname would exceed the limit of SQL Server's default logical log filename.
/// </summary>
internal static class SqlServerDatabaseCreation
{
    /// <summary>
    /// SQL Server errors meaning the identity may not use the master database at all: login failed (18456), cannot open
    /// the database requested by the login (4060), and the server principal cannot access the database (916).
    /// </summary>
    static readonly HashSet<int> _masterUnavailable = [18456, 4060, 916];

    /// <summary>
    /// Serializes database existence checks and creation across kernel processes, before the target can be opened.
    /// </summary>
    /// <remarks>
    /// The lock lives in master. An identity that may not use master - a contained database user, common with Azure SQL
    /// and least-privilege logins - cannot take it, and could not create a database either; for it the existence check
    /// and creation run without the lock, exactly as they did before the lock existed. The existence check only opens
    /// the target, so a database that is already provisioned keeps working.
    /// </remarks>
    /// <param name="connectionString">The target connection string.</param>
    /// <param name="prepareConnection">Prepares the connection with its resolved identity.</param>
    /// <param name="create">The existence check and optional creation; told whether the lock is held.</param>
    /// <param name="cancellationToken">Cancels opening the lock connection.</param>
    /// <returns>The provisioning operation.</returns>
    internal static async Task RunWithLock(
        string connectionString,
        Func<System.Data.Common.DbConnection, Task> prepareConnection,
        Func<bool, Task> create,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var builder = new SqlConnectionStringBuilder(connectionString) { Pooling = false };
        var resource = DatabaseSchemaLock.ResourceFor(builder.InitialCatalog);
        builder.InitialCatalog = "master";
        await using var connection = new SqlConnection(builder.ConnectionString);
        await prepareConnection(connection);
        try
        {
            await SqlConnectionOpenRetry.Open(connection, cancellationToken);
        }
        catch (SqlException ex) when (ex.Errors.Cast<SqlError>().Any(error => _masterUnavailable.Contains(error.Number)))
        {
            await create(false);
            return;
        }

        var creationLock = SqlServerDatabaseSchemaLock.Instance;
        await creationLock.Acquire(connection, resource, DatabaseSchemaLock.DefaultTimeout);
        try
        {
            await create(true);
        }
        finally
        {
            await creationLock.Release(connection, resource);
        }
    }

    /// <summary>
    /// Creates a database with bounded, database-specific logical and physical filenames.
    /// </summary>
    /// <param name="connectionString">The target connection string.</param>
    /// <param name="logger">The logger a blocked read-committed snapshot change is reported to.</param>
    /// <param name="prepareConnection">Optional callback preparing the connection before it opens, for instance with a resolved identity.</param>
    /// <param name="cancellationToken">Cancels opening the creation and snapshot setup connections.</param>
    /// <returns>Whether this call created the database.</returns>
    internal static async Task<bool> Create(
        string connectionString,
        ILogger logger,
        Func<System.Data.Common.DbConnection, Task>? prepareConnection = null,
        CancellationToken cancellationToken = default)
    {
        var builder = new SqlConnectionStringBuilder(connectionString);
        var database = builder.InitialCatalog;
        builder.InitialCatalog = "master";
        await using var connection = new SqlConnection(builder.ConnectionString);
        if (prepareConnection is not null)
        {
            await prepareConnection(connection);
        }

        await SqlConnectionOpenRetry.Open(connection, cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText =
            "DECLARE @dataPath nvarchar(260) = CONVERT(nvarchar(260), SERVERPROPERTY('InstanceDefaultDataPath')); " +
            "DECLARE @logPath nvarchar(260) = CONVERT(nvarchar(260), SERVERPROPERTY('InstanceDefaultLogPath')); " +
            "DECLARE @sql nvarchar(max); " +
            "IF @dataPath IS NULL OR @logPath IS NULL " +
            "    SET @sql = N'CREATE DATABASE ' + QUOTENAME(@database); " +
            "ELSE " +
            "    SET @sql = N'CREATE DATABASE ' + QUOTENAME(@database) " +
            "        + N' ON (NAME = ' + QUOTENAME(@file, '''') " +
            "        + N', FILENAME = N''' + REPLACE(@dataPath + @file + N'.mdf', N'''', N'''''') + N''')' " +
            "        + N' LOG ON (NAME = ' + QUOTENAME(@file + N'_log', '''') " +
            "        + N', FILENAME = N''' + REPLACE(@logPath + @file + N'.ldf', N'''', N'''''') + N''')'; " +
            "EXEC sp_executesql @sql;";
        command.Parameters.AddWithValue("database", database);
        var file = "chronicle_" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(database)));
        command.Parameters.AddWithValue("file", file);
        try
        {
            await command.ExecuteNonQueryAsync();
        }
        catch (SqlException ex) when (ex.Number == 1801)
        {
            // Only CREATE may ignore a duplicate. Never classify an ALTER failure as a duplicate by its message.
            SqlConnection.ClearAllPools();
            return false;
        }

        // Only a database this call created is altered.
        await SqlServerReadCommittedSnapshot.Enable(connectionString, prepareConnection, logger, cancellationToken: cancellationToken);

        // A failed open before creation leaves the pool in its blocking period, so the next open of the new
        // database would fail as if it did not exist. EF Core's own creator clears the pools for the same reason.
        SqlConnection.ClearAllPools();
        return true;
    }
}
