// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Storage.Sql.Connections;
using Microsoft.Data.SqlClient;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.Cluster;

#pragma warning disable CA2100 // Catalog queries use bound values; only trusted catalog identifiers are delimited below.
/// <summary>
/// Reads database and schema metadata without provisioning or migrating candidates.
/// </summary>
/// <param name="connectionString">The configured cluster connection.</param>
/// <param name="prepareConnection">Optional callback preparing every connection before it opens, for instance with a resolved identity.</param>
internal sealed class SqlDatabaseCatalog(string connectionString, Func<DbConnection, Task>? prepareConnection = null)
{
    const string ExactSqlServerName = "name COLLATE Latin1_General_100_BIN2 = @name AND DATALENGTH(name) = DATALENGTH(@name)";

    /// <summary>
    /// Gets the SQL provider.
    /// </summary>
    internal DatabaseType Provider { get; } = connectionString.GetDatabaseType();

    /// <summary>
    /// Gets the configured, unchanged cluster database name.
    /// </summary>
    internal string ClusterName => Provider == DatabaseType.PostgreSql
        ? new NpgsqlConnectionStringBuilder(connectionString).Database!
        : new SqlConnectionStringBuilder(connectionString).InitialCatalog;

    string MaintenanceDatabase => Provider == DatabaseType.PostgreSql ? "postgres" : "master";

    /// <summary>
    /// Selects a physical database while keeping the remaining connection settings.
    /// </summary>
    /// <param name="name">The physical name.</param>
    /// <returns>The connection string.</returns>
    internal string ConnectionString(string name) => Provider == DatabaseType.PostgreSql
        ? new NpgsqlConnectionStringBuilder(connectionString) { Database = name }.ConnectionString
        : new SqlConnectionStringBuilder(connectionString) { InitialCatalog = name }.ConnectionString;

    /// <summary>
    /// Tests whether a candidate database already exists.
    /// </summary>
    /// <param name="name">The physical name.</param>
    /// <returns>Whether it exists.</returns>
    internal async Task<bool> Exists(string name)
    {
        await using var connection = await Open(Provider == DatabaseType.PostgreSql ? "postgres" : "master");
        var sql = Provider == DatabaseType.PostgreSql
            ? "SELECT COUNT(*) FROM pg_database WHERE datname::text COLLATE \"C\" = @name"
            : "SELECT COUNT(*) FROM sys.databases WHERE name = @name";
        await using var command = Command(connection, sql, ("name", name));
        return Convert.ToInt64(await command.ExecuteScalarAsync()) != 0;
    }

    /// <summary>
    /// Compares candidates using the provider's database-name equality.
    /// </summary>
    /// <param name="left">The first name.</param>
    /// <param name="right">The second name.</param>
    /// <param name="cancellationToken">Cancels the comparison.</param>
    /// <returns>Whether they name one database.</returns>
    internal async Task<bool> Equal(string left, string right, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (Provider == DatabaseType.PostgreSql)
        {
            return string.Equals(left, right, StringComparison.Ordinal);
        }

        await using var connection = await Open("master", cancellationToken);

        // master uses the server's collation, including on servers with case-sensitive names.
        await using var command = Command(connection, "SELECT CASE WHEN @left COLLATE DATABASE_DEFAULT = @right COLLATE DATABASE_DEFAULT THEN 1 ELSE 0 END", ("left", left), ("right", right));
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken)) == 1;
    }

    /// <summary>
    /// Reads user table names and their columns for ownership classification.
    /// </summary>
    /// <param name="name">The existing physical database.</param>
    /// <returns>Tables with their columns.</returns>
    internal async Task<IReadOnlyDictionary<string, string[]>> Tables(string name)
    {
        await using var connection = await Open(name);
        var sql = Provider == DatabaseType.PostgreSql
            ? "SELECT table_name, column_name FROM information_schema.columns WHERE table_schema = current_schema()"
            : "SELECT TABLE_NAME, COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA = SCHEMA_NAME()";
        await using var command = Command(connection, sql);
        await using var reader = await command.ExecuteReaderAsync();
        var columns = new List<(string Table, string Column)>();
        while (await reader.ReadAsync())
        {
            columns.Add((reader.GetString(0), reader.GetString(1)));
        }

        return columns.GroupBy(column => column.Table, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.Select(column => column.Column).ToArray(), StringComparer.Ordinal);
    }

    /// <summary>
    /// Reads schema ownership from an existing migration history table.
    /// </summary>
    /// <param name="name">The existing database.</param>
    /// <returns>The applied migrations.</returns>
    internal async Task<string[]> MigrationHistory(string name)
    {
        await using var connection = await Open(name);
        var sql = Provider == DatabaseType.PostgreSql
            ? "SELECT \"MigrationId\" FROM \"__EFMigrationsHistory\""
            : "SELECT [MigrationId] FROM [__EFMigrationsHistory]";
        await using var command = Command(connection, sql);
        await using var reader = await command.ExecuteReaderAsync();
        var migrations = new List<string>();
        while (await reader.ReadAsync())
        {
            migrations.Add(reader.GetString(0));
        }

        return migrations.ToArray();
    }

    /// <summary>Tests exact database-name existence on the maintenance connection.</summary>
    /// <param name="name">The bound physical name.</param>
    /// <returns>Whether a database of exactly that name exists.</returns>
    internal async Task<bool> ExistsExactly(string name)
    {
        await using var connection = await Open(MaintenanceDatabase);
        return await ExistsExactly(connection, name);
    }

    /// <summary>Creates a PostgreSQL database without treating the loss of a creation race as ownership.</summary>
    /// <param name="name">The bound physical name.</param>
    /// <param name="cancellationToken">Cancels opening the connection or creating the database.</param>
    /// <returns>Whether the CREATE statement succeeded.</returns>
    internal async Task<bool> CreatePostgreSql(string name, CancellationToken cancellationToken)
    {
        await using var connection = await Open(MaintenanceDatabase, cancellationToken);
        var identifier = name.Replace("\"", "\"\"", StringComparison.Ordinal);
        await using var create = Command(connection, $"CREATE DATABASE \"{identifier}\"");
        try
        {
            await create.ExecuteNonQueryAsync(cancellationToken);
            return true;
        }
        catch (PostgresException error) when (error.SqlState == PostgresErrorCodes.DuplicateDatabase ||
            (error.SqlState == PostgresErrorCodes.UniqueViolation && error.ConstraintName == "pg_database_datname_index"))
        {
            return false;
        }
    }

    /// <summary>Drops only the exact database, provided the issuing lifecycle still authorizes the effect.</summary>
    /// <param name="name">The bound physical name.</param>
    /// <param name="stillRemoving">Re-checks the persisted removal checkpoint immediately before destructive work.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="NamespaceDatabaseCouldNotBeDropped">The provider failed to complete the drop.</exception>
    internal async Task Drop(string name, Func<Task<bool>> stillRemoving)
    {
        try
        {
            await using var connection = await Open(MaintenanceDatabase);
            if (!await ExistsExactly(connection, name)) return;
            if (Provider == DatabaseType.PostgreSql)
            {
                await DropPostgreSql(connection, name, stillRemoving);
            }
            else
            {
                await DropSqlServer(connection, name, stillRemoving);
            }
        }
        catch (DbException error)
        {
            throw new NamespaceDatabaseCouldNotBeDropped(Provider, name, error);
        }
    }

    static async Task DropPostgreSql(DbConnection connection, string name, Func<Task<bool>> stillRemoving)
    {
        await using var version = Command(connection, "SELECT current_setting('server_version_num')::int");
        var supportsForce = Convert.ToInt32(await version.ExecuteScalarAsync()) >= 130000;
        var identifier = name.Replace("\"", "\"\"", StringComparison.Ordinal);
        await using var drop = Command(connection, $"DROP DATABASE IF EXISTS \"{identifier}\"{(supportsForce ? " WITH (FORCE)" : string.Empty)}");
        if (!supportsForce)
        {
            await using var terminate = Command(
                connection,
                "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname::text COLLATE \"C\" = @name AND pid <> pg_backend_pid()",
                ("name", name));
            if (!await stillRemoving()) return;
            await terminate.ExecuteNonQueryAsync();
        }

        if (await stillRemoving()) await drop.ExecuteNonQueryAsync();
    }

    static async Task DropSqlServer(DbConnection connection, string name, Func<Task<bool>> stillRemoving)
    {
        // Azure SQL Database's master connection cannot see sessions on another database. Try DROP directly there.
        const string targetSessions = "SELECT session_id FROM sys.dm_exec_sessions WHERE is_user_process = 1 AND session_id <> @@SPID " +
            $"AND database_id = (SELECT database_id FROM sys.databases WHERE {ExactSqlServerName})";
        var sessions = new List<short>();
        await using (var list = Command(connection, $"SELECT session_id FROM ({targetSessions}) AS sessions WHERE CONVERT(int, SERVERPROPERTY('EngineEdition')) <> 5", ("name", name)))
        await using (var reader = await list.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync()) sessions.Add(reader.GetInt16(0));
        }

        foreach (var session in sessions)
        {
            // Re-check the database of the session in case its id has been reused since enumeration.
            const string killSql = $"IF CONVERT(smallint, @session) IN ({targetSessions}) BEGIN " +
                "DECLARE @sql nvarchar(20) = N'KILL ' + CONVERT(nvarchar(6), CONVERT(smallint, @session)); " +
                "BEGIN TRY EXEC (@sql); END TRY BEGIN CATCH IF ERROR_NUMBER() <> 6101 THROW; END CATCH; END;";
            await using var kill = Command(connection, killSql, ("name", name), ("session", session.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            if (!await stillRemoving()) return;
            await kill.ExecuteNonQueryAsync();
        }

        // If a new session races the drop, let the error enter lifecycle recovery without changing database mode.
        const string dropSql = $"IF EXISTS (SELECT 1 FROM sys.databases WHERE {ExactSqlServerName}) BEGIN " +
            "DECLARE @sql nvarchar(max) = N'DROP DATABASE ' + QUOTENAME(@name); EXEC (@sql); END;";
        await using var drop = Command(connection, dropSql, ("name", name));
        if (await stillRemoving()) await drop.ExecuteNonQueryAsync();
    }

    static DbCommand Command(DbConnection connection, string sql, params (string Name, string Value)[] values)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in values)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value;
            command.Parameters.Add(parameter);
        }

        return command;
    }

    async Task<bool> ExistsExactly(DbConnection connection, string name)
    {
        var sql = Provider == DatabaseType.PostgreSql
            ? "SELECT datname FROM pg_database WHERE datname::text COLLATE \"C\" = @name"
            : $"SELECT name FROM sys.databases WHERE {ExactSqlServerName}";
        await using var command = Command(connection, sql, ("name", name));
        return string.Equals(await command.ExecuteScalarAsync() as string, name, StringComparison.Ordinal);
    }

    async Task<DbConnection> Open(string name, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var connection = CreateConnection(name);
        try
        {
            if (prepareConnection is not null)
            {
                await prepareConnection(connection);
            }

            await SqlConnectionOpenRetry.Open(connection.OpenAsync, cancellationToken: cancellationToken);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    /// <summary>
    /// Probes of a candidate SQL Server database are not pooled: a pooled session would stay in the candidate, idle, and block
    /// the exclusive access that enabling read-committed snapshot on a new database needs.
    /// </summary>
    /// <param name="name">The physical database name.</param>
    /// <returns>The connection.</returns>
    DbConnection CreateConnection(string name) => Provider == DatabaseType.PostgreSql
        ? new NpgsqlConnection(ConnectionString(name))
        : new SqlConnection(name == "master" ? ConnectionString(name) : new SqlConnectionStringBuilder(ConnectionString(name)) { Pooling = false }.ConnectionString);
}
