// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Data;
using Cratis.Arc.EntityFrameworkCore;
using Cratis.Arc.EntityFrameworkCore.Json;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.Connections;
using Cratis.Chronicle.Storage.Sql.Schema;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

#pragma warning disable SA1204 // Static helpers placed after the public methods that drive them.
#pragma warning disable CA2100 // Table and column names are internal constants, not user input.

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;

/// <summary>
/// Represents an implementation of <see cref="IReadModelMigrator"/> that creates the read-model table
/// with the column shape derived from the read model's <see cref="Schemas.JsonSchema"/>.
/// Each leaf property in the schema becomes a typed column; arrays and nested objects become a JSON
/// column (jsonb on PostgreSQL, nvarchar(max) on SQL Server, text on SQLite).
/// </summary>
/// <param name="dateTimeColumnGate">The cluster compatibility check for storing PostgreSQL DateTime columns as instants, if available.</param>
/// <param name="tableMigrator">The <see cref="ITableMigrator{TContext}"/> for migrating tables.</param>
/// <param name="logger">The <see cref="ILogger{ReadModelMigrator}"/> for logging.</param>
/// <param name="options">The kernel configuration, including the shadow-index DDL timeout.</param>
/// <param name="timeProvider">The clock used for shadow-index DDL deadlines, or the system clock.</param>
public class ReadModelMigrator(
    IPostgreSqlDateTimeColumnGate? dateTimeColumnGate,
    ITableMigrator<ReadModelDbContext> tableMigrator,
    ILogger<ReadModelMigrator> logger,
    IOptions<ChronicleOptions>? options = null,
    TimeProvider? timeProvider = null) : IReadModelMigrator
{
    static readonly ConcurrentDictionary<string, bool> _columnMigrations = new();
    readonly SqlStorageTelemetry _telemetry = new(options?.Value?.Telemetry.MetricNames ?? MetricNames.Legacy);

    /// <summary>Initializes a new instance of the <see cref="ReadModelMigrator"/> class without cluster release information.</summary>
    /// <param name="tableMigrator">The table migrator.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="options">The kernel configuration.</param>
    /// <param name="timeProvider">The clock used for shadow-index DDL deadlines.</param>
    public ReadModelMigrator(
        ITableMigrator<ReadModelDbContext> tableMigrator,
        ILogger<ReadModelMigrator> logger,
        IOptions<ChronicleOptions>? options = null,
        TimeProvider? timeProvider = null)
        : this(null, tableMigrator, logger, options, timeProvider)
    {
    }

    /// <inheritdoc/>
    public async Task EnsureTableMigrated(string tableName, ReadModelDbContext context)
    {
        if (Sinks.SinkProvenanceSchema.IsMetadata(tableName))
        {
            await Sinks.SinkProvenanceSchema.Ensure(context);
            return;
        }

        await tableMigrator.EnsureTableMigrated(tableName, context, CreateTable);
        await EnsureMissingColumnsAdded(tableName, context);
    }

    /// <inheritdoc/>
    public async Task<bool> EnsureSinkClaims(ReadModelDbContext context)
    {
        if (Sinks.SinkClaimsColumn.Collides(context))
        {
            return false;
        }

        var column = new Sinks.SinkClaimsColumn(context);
        if (await column.Exists())
        {
            return true;
        }

        if (SinkCycleReceiptSchema.IsVerify(context))
        {
            return false;
        }

        await DatabaseSchemaLock.Run(
            context,
            async () =>
            {
                if (await column.Exists())
                {
                    return;
                }

                try
                {
                    await column.Add();
                }
                catch (Exception exception) when (IsDuplicateColumn(exception))
                {
                    if (!await column.Exists())
                    {
                        throw;
                    }
                }
            },
            _telemetry);
        return true;
    }

    /// <inheritdoc/>
    public async Task<bool> ProbeExistingTable(string tableName, ReadModelDbContext context)
    {
        if (!await TableMigrator<ReadModelDbContext>.TableExists(context, tableName))
        {
            return false;
        }

        var connectionString = context.Database.GetConnectionString() ?? string.Empty;
        var columnsKey = string.Join('|', context.Columns.Select(c => c.Name)) + string.Join('|', ShadowColumns.For(context).Select(c => c.Name));
        var cacheKey = $"{connectionString}:{tableName}:probe:{columnsKey}";
        if (_columnMigrations.ContainsKey(cacheKey))
        {
            return true;
        }

        // Only a complete shape is remembered; a table that may still be migrated is looked at again.
        if (!ExistingTableShape.IsComplete(context, await GetExistingColumnNames(context, tableName)))
        {
            return false;
        }

        _columnMigrations.TryAdd(cacheKey, true);
        return true;
    }

    /// <inheritdoc/>
    public async Task EnsureReplayPromotions(ReadModelDbContext context)
    {
        try
        {
            await tableMigrator.EnsureTableMigrated(WellKnownTableNames.ReplayPromotions, context, CreateReplayPromotions);
        }
        catch (Exception exception) when (IsDuplicateTable(exception))
        {
            // Another silo may have created the shared marker table. Recheck through the migrator;
            // do not cache success merely because a CREATE failed.
            await tableMigrator.EnsureTableMigrated(WellKnownTableNames.ReplayPromotions, context, CreateReplayPromotions);
        }
    }

    /// <inheritdoc/>
    public async Task EnsureSinkCycleReceipts(ReadModelDbContext context)
    {
        if (SinkCycleReceiptSchema.IsVerify(context))
        {
            // Verify never creates the table: it only checks, read-only, that it was provisioned explicitly.
            await SinkCycleReceiptSchema.Validate(context);
            return;
        }

        try
        {
            await tableMigrator.EnsureTableMigrated(WellKnownTableNames.SinkCycleReceipts, context, CreateSinkCycleReceipts);
        }
        catch (Exception exception) when (IsDuplicateTable(exception))
        {
            // Another silo may have created the shared table. Recheck through the migrator.
            await tableMigrator.EnsureTableMigrated(WellKnownTableNames.SinkCycleReceipts, context, CreateSinkCycleReceipts);
        }
    }

    /// <inheritdoc/>
    public async Task EnsureSinkAppliedPositions(ReadModelDbContext context)
    {
        if (SinkCycleReceiptSchema.IsVerify(context))
        {
            await SinkAppliedPositionSchema.Validate(context);
            return;
        }

        try
        {
            await tableMigrator.EnsureTableMigrated(WellKnownTableNames.SinkAppliedPositions, context, CreateSinkAppliedPositions);
        }
        catch (Exception exception) when (IsDuplicateTable(exception))
        {
            await tableMigrator.EnsureTableMigrated(WellKnownTableNames.SinkAppliedPositions, context, CreateSinkAppliedPositions);
        }
    }

    /// <inheritdoc/>
    public void ClearMigrationCache(string connectionStringPrefix)
    {
        tableMigrator.ClearMigrationCacheForConnectionString(connectionStringPrefix);
        foreach (var key in _columnMigrations.Keys.Where(k => k.StartsWith(connectionStringPrefix, StringComparison.OrdinalIgnoreCase)))
        {
            _columnMigrations.TryRemove(key, out _);
        }
    }

    async Task CreateReplayPromotions(ReadModelDbContext context, string tableName)
    {
        var migrationBuilder = new MigrationBuilder(context.Database.ProviderName);
        migrationBuilder.CreateTable(
            name: tableName,
            columns: table => new
            {
                Id = table.StringColumn(migrationBuilder, maxLength: 64, nullable: false),
                ContainerName = table.StringColumn(migrationBuilder, nullable: false),
                RevertContainerName = table.StringColumn(migrationBuilder, nullable: false),
                BackupTableName = table.StringColumn(migrationBuilder, nullable: true)
            },
            constraints: table => table.PrimaryKey($"PK_{tableName}", promotion => promotion.Id));
        await tableMigrator.ExecuteMigrationOperations(context, migrationBuilder);
    }

    async Task CreateSinkAppliedPositions(ReadModelDbContext context, string tableName) =>
        await tableMigrator.ExecuteMigrationOperations(context, SinkAppliedPositionSchema.CreateOperations(context.Database.ProviderName, tableName));

    async Task CreateSinkCycleReceipts(ReadModelDbContext context, string tableName)
    {
        var migrationBuilder = SinkCycleReceiptSchema.CreateOperations(context.Database.ProviderName, tableName, context.Database.GetDatabaseType());
        await tableMigrator.ExecuteMigrationOperations(context, migrationBuilder);
    }

    async Task EnsureMissingColumnsAdded(string tableName, ReadModelDbContext context)
    {
        // Build a cache key that covers this connection string, table, and exact column set.
        // When the schema changes the key changes and we re-check the database.
        var connectionString = context.Database.GetConnectionString() ?? string.Empty;
        var columns = BuildColumnOperations(context, tableName).ToArray();
        var columnsKey = string.Join('|', columns.Select(c => c.Name)) + string.Join('|', ShadowColumns.IndexedFor(context));
        var cacheKey = $"{connectionString}:{tableName}:{columnsKey}";

        if (_columnMigrations.ContainsKey(cacheKey))
        {
            return;
        }

        var existingColumns = await GetExistingColumnNames(context, tableName);
        var missingColumns = columns
            .Where(col => !existingColumns.Contains(col.Name))
            .ToList();

        if (missingColumns.Count > 0)
        {
            logger.AddingMissingColumns(missingColumns.Count, tableName, string.Join(',', missingColumns.Select(c => c.Name)));
            await DatabaseSchemaLock.Run(context, () => AddMissingColumns(tableName, context, missingColumns), _telemetry);
        }

        var execution = new Sinks.ReadModelIndexOperations.Execution(Online: true, CommandTimeout: (options?.Value.Sql ?? new()).ShadowIndexDdlTimeoutSeconds, Logger: logger);
        if (await ShadowColumnIndexes.NeedsReconciliation(context))
        {
            await DatabaseSchemaLock.Run(context, () => ShadowColumnIndexes.Ensure(context, execution, timeProvider ?? TimeProvider.System), _telemetry);
        }

        // Outside the database-wide lock and only when the marker index is missing: the build takes only its own
        // table's lock. When another kernel is still building it, leave the table uncached so a later activation
        // ensures the index again.
        if (await InitializedMarkerIndex.NeedsIndex(context) &&
            !await InitializedMarkerIndex.Ensure(context, execution, timeProvider ?? TimeProvider.System))
        {
            return;
        }
        _columnMigrations.TryAdd(cacheKey, true);
    }

    async Task AddMissingColumns(string tableName, ReadModelDbContext context, IReadOnlyList<AddColumnOperation> missingColumns)
    {
        UseInstantDateTimeColumns(context.Database.GetDatabaseType(), missingColumns);

        foreach (var column in missingColumns)
        {
            // Each addition has its own transaction so a duplicate cannot roll back or skip other columns.
            var migrationBuilder = new MigrationBuilder(context.Database.ProviderName);
            var op = column;
            if (column.Name != WellKnownProperties.ReadModelInstanceInitialized)
            {
                op.IsNullable = true;
            }
            migrationBuilder.Operations.Add(op);

            try
            {
                await tableMigrator.ExecuteMigrationOperations(context, migrationBuilder);
            }
            catch (Exception exception) when (IsDuplicateColumn(exception))
            {
                // Another kernel added the column after our schema snapshot. Adopt only that column.
                if (!await tableMigrator.ColumnExists(context, tableName, column.Name))
                {
                    throw;
                }
            }
        }
    }

    static bool IsDuplicateTable(Exception exception) => exception switch
    {
        PostgresException postgres => postgres.SqlState == PostgresErrorCodes.DuplicateTable || postgres.SqlState == PostgresErrorCodes.UniqueViolation,
        SqlException sql => sql.Number == 2714,
        SqliteException sqlite => sqlite.SqliteErrorCode == 1 && sqlite.Message.Contains("already exists", StringComparison.OrdinalIgnoreCase),
        _ => false
    };

    static bool IsDuplicateColumn(Exception exception) => exception switch
    {
        PostgresException postgres => postgres.SqlState == PostgresErrorCodes.DuplicateColumn,
        SqlException sql => sql.Number == 2705,
        SqliteException sqlite => sqlite.SqliteErrorCode == 1 && sqlite.Message.Contains("duplicate column name:", StringComparison.OrdinalIgnoreCase),
        _ => false
    };

    static async Task<HashSet<string>> GetExistingColumnNames(ReadModelDbContext context, string tableName)
    {
        var connection = context.Database.GetDbConnection();
        var alreadyOpen = connection.State == ConnectionState.Open;
        if (!alreadyOpen)
        {
            await SqlConnectionOpenRetry.Open(connection);
        }

        try
        {
            await using var command = connection.CreateCommand();
            int nameOrdinal;

            if (context.Database.IsNpgsql())
            {
                command.CommandText = "SELECT column_name FROM information_schema.columns WHERE table_schema = current_schema() AND table_name = @table";
                nameOrdinal = 0;
            }
            else if (context.Database.IsSqlServer())
            {
                command.CommandText = "SELECT COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA = SCHEMA_NAME() AND TABLE_NAME = @table";
                nameOrdinal = 0;
            }
            else
            {
                // table_xinfo includes VIRTUAL generated columns (hidden=2).
                command.CommandText = "SELECT name FROM pragma_table_xinfo(@table)";
                nameOrdinal = 0;
            }

            command.AddName("table", tableName);
            var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                columns.Add(reader.GetString(nameOrdinal));
            }

            return columns;
        }
        finally
        {
            if (!alreadyOpen)
            {
                await connection.CloseAsync();
            }
        }
    }

    async Task CreateTable(ReadModelDbContext context, string tableName)
    {
        logger.CreatingReadModelTable(tableName);

        var migrationBuilder = new MigrationBuilder(context.Database.ProviderName);
        var databaseType = migrationBuilder.GetDatabaseType();

        var createTable = new CreateTableOperation
        {
            Name = tableName
        };

        createTable.Columns.AddRange(BuildColumnOperations(context, tableName));
        UseInstantDateTimeColumns(databaseType, createTable.Columns);

        if (ReplayContainerNames.HasReservedPrefix(tableName) && !Sinks.SinkClaimsColumn.Collides(context))
        {
            createTable.Columns.Add(new AddColumnOperation
            {
                Name = SinkClaims.Column,
                Table = tableName,
                ClrType = typeof(string),
                ColumnType = Sinks.SinkClaimsColumn.StoreType(databaseType),
                IsNullable = true
            });
        }

        var key = context.Columns.FirstOrDefault(column => column.IsKey);

        if (key is not null)
        {
            createTable.PrimaryKey = new AddPrimaryKeyOperation
            {
                Name = PrimaryKeyNames.For(databaseType, tableName),
                Table = tableName,
                Columns = [key.Name]
            };
        }

        migrationBuilder.Operations.Add(createTable);

        await tableMigrator.ExecuteMigrationOperations(context, migrationBuilder);
    }

    void UseInstantDateTimeColumns(DatabaseType databaseType, IEnumerable<AddColumnOperation> columns)
    {
        if (databaseType != DatabaseType.PostgreSql || dateTimeColumnGate is null)
        {
            return;
        }

        var dateTimeColumns = columns.Where(column => (Nullable.GetUnderlyingType(column.ClrType) ?? column.ClrType) == typeof(DateTime)).ToArray();
        if (dateTimeColumns.Length > 0 && dateTimeColumnGate.IsReached())
        {
            foreach (var column in dateTimeColumns)
            {
                column.ColumnType = "TIMESTAMPTZ";
            }
        }
    }

    IEnumerable<AddColumnOperation> BuildColumnOperations(ReadModelDbContext context, string tableName) =>
        context.Columns.Select(column => BuildAddColumnOperation(column, context.Database.GetDatabaseType(), tableName))
            .Concat(ShadowColumns.For(context, name => ShadowColumns.Collision(logger, tableName, name)));

    static AddColumnOperation BuildAddColumnOperation(ProjectedColumn column, DatabaseType databaseType, string tableName)
    {
        var op = new AddColumnOperation
        {
            Name = column.Name,
            Table = tableName,
            ClrType = MapClrType(column),
            ColumnType = GetColumnType(column, databaseType),
            IsNullable = column.IsNullable && !column.IsKey
        };

        if (column.Name == WellKnownProperties.ReadModelInstanceInitialized)
        {
            // Older SQL rows have no evidence of being placeholders. Treating them as uninitialized
            // would replace legitimately null properties with initial values on their next root event.
            op.DefaultValue = true;
        }

        if (column.IsJson)
        {
            op.AddAnnotation(JsonColumnMigrationExtensions.CratisColumnTypeAnnotation, JsonColumnMigrationExtensions.JsonColumnType);
        }

        return op;
    }

    static Type MapClrType(ProjectedColumn column)
    {
        if (column.IsJson)
        {
            return typeof(string);
        }

        // SQLite has no native Guid type; the EF model uses a string-converted Guid for SQLite (see
        // ReadModelDbContext) but the migration column type itself is still chosen from the
        // ColumnTypeMappings table — we keep ClrType=Guid here so the EF model and the migration agree.
        return column.ClrType;
    }

    static string? GetColumnType(ProjectedColumn column, DatabaseType databaseType)
    {
        if (column.IsJson)
        {
            return databaseType switch
            {
                DatabaseType.PostgreSql => "jsonb",
                DatabaseType.SqlServer => "nvarchar(max)",
                _ => "TEXT"
            };
        }

        var clr = column.ClrType;
        if (clr == typeof(string))
        {
            return databaseType switch
            {
                DatabaseType.PostgreSql => column.IsKey ? "VARCHAR(200)" : "TEXT",
                DatabaseType.SqlServer => column.SqlServerStringType,
                _ => "TEXT"
            };
        }

        if (clr == typeof(Guid) || clr == typeof(Guid?))
        {
            return databaseType switch
            {
                DatabaseType.PostgreSql => "UUID",
                DatabaseType.SqlServer => "UNIQUEIDENTIFIER",
                _ => "TEXT"
            };
        }

        if (clr == typeof(bool) || clr == typeof(bool?))
        {
            return databaseType switch
            {
                DatabaseType.PostgreSql => "BOOLEAN",
                DatabaseType.SqlServer => "BIT",
                _ => "INTEGER"
            };
        }

        if (clr == typeof(DateTimeOffset) || clr == typeof(DateTimeOffset?))
        {
            return databaseType switch
            {
                DatabaseType.PostgreSql => "TIMESTAMPTZ",
                DatabaseType.SqlServer => "DATETIMEOFFSET",
                _ => "TEXT"
            };
        }

        if (clr == typeof(DateTime) || clr == typeof(DateTime?))
        {
            return databaseType switch
            {
                DatabaseType.PostgreSql => "TIMESTAMP",
                DatabaseType.SqlServer => "DATETIME2",
                _ => "TEXT"
            };
        }

        if (clr == typeof(DateOnly) || clr == typeof(DateOnly?))
        {
            return databaseType switch
            {
                DatabaseType.PostgreSql => "DATE",
                DatabaseType.SqlServer => "DATE",
                _ => "TEXT"
            };
        }

        if (clr == typeof(TimeOnly) || clr == typeof(TimeOnly?))
        {
            return databaseType switch
            {
                DatabaseType.PostgreSql => "TIME",
                DatabaseType.SqlServer => "TIME",
                _ => "TEXT"
            };
        }

        // Numeric types — match the same mapping Arc's NumberColumn helper produces.
        var unwrapped = Nullable.GetUnderlyingType(clr) ?? clr;
        return databaseType switch
        {
            DatabaseType.PostgreSql => unwrapped.Name switch
            {
                nameof(Byte) or nameof(SByte) or nameof(Int16) => "SMALLINT",
                nameof(UInt16) or nameof(Int32) => "INTEGER",
                nameof(UInt32) or nameof(Int64) => "BIGINT",
                nameof(UInt64) => "NUMERIC(20,0)",
                nameof(Single) => "REAL",
                nameof(Double) => "DOUBLE PRECISION",
                nameof(Decimal) => "NUMERIC",
                _ => "TEXT"
            },
            DatabaseType.SqlServer => unwrapped.Name switch
            {
                nameof(Byte) => "TINYINT",
                nameof(SByte) or nameof(Int16) => "SMALLINT",
                nameof(UInt16) or nameof(Int32) => "INT",
                nameof(UInt32) or nameof(Int64) => "BIGINT",
                nameof(UInt64) => "DECIMAL(20,0)",
                nameof(Single) => "REAL",
                nameof(Double) => "FLOAT",
                nameof(Decimal) => "DECIMAL(38,18)",
                _ => "NVARCHAR(MAX)"
            },
            _ => unwrapped.Name switch
            {
                nameof(Single) or nameof(Double) => "REAL",
                nameof(Decimal) => "TEXT",
                _ => "INTEGER"
            }
        };
    }
}
