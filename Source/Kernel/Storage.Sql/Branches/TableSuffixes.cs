// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Concepts.Branches;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cratis.Chronicle.Storage.Sql.Branches;

/// <summary>
/// Represents the rules by which the tables of a branch are named in its origin's event store database.
/// </summary>
/// <remarks>
/// <para>
/// A branch has no database of its own. Every table it needs - its event sequences, observer state, failed partitions,
/// constraints, jobs and the history of its migrations - is the table main has, named with its suffix
/// (<see cref="DatabaseName.WithSuffix"/>), in its origin's event store database: the namespace's for a branch of main,
/// the rehearsal's own for a branch of a rehearsal. A rehearsal has an event store database of its own and keeps main's
/// table names in it.
/// </para>
/// <para>
/// A context configured with <see cref="Configure{TDbContext}"/> names every table of its model with the suffix, and
/// runs the migrations main runs against the suffixed tables, recorded in a suffixed history table. So the tables are
/// created the first time the branch uses them, and dropped with it.
/// </para>
/// </remarks>
public static class TableSuffixes
{
    /// <summary>
    /// The annotation on an entity type holding the name main has for its table.
    /// </summary>
    public const string LogicalTableAnnotation = "Cratis:LogicalTable";

    /// <summary>
    /// The name main's migration history table has.
    /// </summary>
    public const string MigrationsHistoryTable = "__EFMigrationsHistory";

    static readonly MethodInfo _addOrUpdateExtension = typeof(IDbContextOptionsBuilderInfrastructure).GetMethod(nameof(IDbContextOptionsBuilderInfrastructure.AddOrUpdateExtension))!;

    /// <summary>
    /// Get the suffix a database context names its tables with.
    /// </summary>
    /// <param name="context">The <see cref="DbContext"/>.</param>
    /// <returns>The <see cref="BranchSuffix"/>, or <see cref="BranchSuffix.None"/> for main.</returns>
    public static BranchSuffix Of(DbContext context) =>
        context.GetService<IDbContextOptions>().FindExtension<TableSuffixOptionsExtension>()?.Suffix ?? BranchSuffix.None;

    /// <summary>
    /// Get the physical name of a table, index or constraint for a database context.
    /// </summary>
    /// <param name="context">The <see cref="DbContext"/>.</param>
    /// <param name="name">The name main has.</param>
    /// <returns>The name unchanged for main, otherwise the suffixed name.</returns>
    public static string Name(DbContext context, string name) => Name(Of(context), name, ProviderOf(context));

    /// <summary>
    /// Get the provider a database context connects to.
    /// </summary>
    /// <param name="context">The <see cref="DbContext"/>.</param>
    /// <returns>The <see cref="DatabaseType"/>.</returns>
    public static DatabaseType ProviderOf(DbContext context)
    {
        if (context.Database.IsNpgsql())
        {
            return DatabaseType.PostgreSql;
        }

        return context.Database.IsSqlServer() ? DatabaseType.SqlServer : DatabaseType.Sqlite;
    }

    /// <summary>
    /// Get the physical name of a table, index or constraint for a suffix.
    /// </summary>
    /// <param name="suffix">The <see cref="BranchSuffix"/>.</param>
    /// <param name="name">The name main has, or a name that already carries the suffix.</param>
    /// <param name="provider">The <see cref="DatabaseType"/> whose identifier limit applies.</param>
    /// <returns>The name unchanged for main or when it already carries the suffix, otherwise the suffixed name.</returns>
    public static string Name(BranchSuffix suffix, string name, DatabaseType provider) =>
        suffix.IsNone || Carries(name, suffix) ? name : DatabaseName.WithSuffix(name, suffix, provider);

    /// <summary>
    /// Check whether a name already carries a suffix.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="suffix">The <see cref="BranchSuffix"/>.</param>
    /// <returns>True if the name carries it; names main has never hold the separator.</returns>
    public static bool Carries(string name, BranchSuffix suffix) =>
        !suffix.IsNone && name.Contains($"{BranchSuffix.Separator}{suffix.Value}", StringComparison.Ordinal);

    /// <summary>
    /// Check whether a table in the database belongs to a rehearsal or branch.
    /// </summary>
    /// <param name="table">The physical table name.</param>
    /// <param name="suffix">The <see cref="BranchSuffix"/>.</param>
    /// <returns>True if the table ends with exactly this suffix, and not with that of a branch of a rehearsal.</returns>
    public static bool Owns(string table, BranchSuffix suffix)
    {
        var tail = $"{BranchSuffix.Separator}{suffix.Value}";
        if (suffix.IsNone || table.Length <= tail.Length || !table.EndsWith(tail, StringComparison.Ordinal))
        {
            return false;
        }

        // A clipped name keeps a hash between the name and the suffix: 'name~0123456789abcdef~suffix'.
        var rest = table[..^tail.Length];
        var separator = rest.LastIndexOf(BranchSuffix.Separator);
        return separator < 0 || (IsHash(rest[(separator + 1)..]) && !rest[..separator].Contains(BranchSuffix.Separator));
    }

    /// <summary>
    /// Get the provider database context options connect to.
    /// </summary>
    /// <param name="options">The <see cref="DbContextOptions"/>.</param>
    /// <returns>The <see cref="DatabaseType"/>.</returns>
    public static DatabaseType ProviderOf(DbContextOptions options)
    {
        var provider = options.Extensions.OfType<Microsoft.EntityFrameworkCore.Infrastructure.RelationalOptionsExtension>().First().GetType().Name;
        if (provider.StartsWith("Npgsql", StringComparison.Ordinal))
        {
            return DatabaseType.PostgreSql;
        }

        return provider.StartsWith("SqlServer", StringComparison.Ordinal) ? DatabaseType.SqlServer : DatabaseType.Sqlite;
    }

    /// <summary>
    /// Configure database context options to work for a rehearsal or branch.
    /// </summary>
    /// <typeparam name="TDbContext">The type of <see cref="DbContext"/>.</typeparam>
    /// <param name="builder">The <see cref="DbContextOptionsBuilder{TContext}"/>.</param>
    /// <param name="suffix">The <see cref="BranchSuffix"/>; nothing changes for <see cref="BranchSuffix.None"/>.</param>
    /// <param name="provider">The <see cref="DatabaseType"/> the context connects to.</param>
    public static void Configure<TDbContext>(DbContextOptionsBuilder<TDbContext> builder, BranchSuffix suffix, DatabaseType provider)
        where TDbContext : DbContext
    {
        if (suffix.IsNone)
        {
            return;
        }

        var infrastructure = (IDbContextOptionsBuilderInfrastructure)builder;
        infrastructure.AddOrUpdateExtension(new TableSuffixOptionsExtension(suffix));

        // The relational extension is provider specific; it is replaced as the type it is.
        var relational = Microsoft.EntityFrameworkCore.Infrastructure.RelationalOptionsExtension.Extract(builder.Options)
            .WithMigrationsHistoryTableName(Name(suffix, MigrationsHistoryTable, provider));
        _addOrUpdateExtension.MakeGenericMethod(relational.GetType()).Invoke(infrastructure, [relational]);

        builder
            .ReplaceService<Microsoft.EntityFrameworkCore.Infrastructure.IModelCustomizer, TableSuffixModelCustomizer>()
            .ReplaceService<Microsoft.EntityFrameworkCore.Infrastructure.IModelCacheKeyFactory, TableSuffixModelCacheKeyFactory>();
        switch (provider)
        {
            case DatabaseType.PostgreSql:
                builder.ReplaceService<IMigrationsSqlGenerator, TableSuffixMigrationsSqlGeneratorForPostgreSQL>();
                break;

            case DatabaseType.SqlServer:
                builder.ReplaceService<IMigrationsSqlGenerator, TableSuffixMigrationsSqlGeneratorForSqlServer>();
                break;

            default:
                builder.ReplaceService<IMigrationsSqlGenerator, TableSuffixMigrationsSqlGeneratorForSqlite>();
                break;
        }
    }

    static bool IsHash(string value) => value.Length == 16 && value.All(c => c is (>= '0' and <= '9') or (>= 'a' and <= 'f'));
}
