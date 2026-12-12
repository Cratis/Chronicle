// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace Cratis.Chronicle.Storage.Sql.Branches;

/// <summary>
/// Represents the rewriting of the SQL main's migrations generate into SQL against the tables of a rehearsal or branch.
/// </summary>
/// <remarks>
/// <para>
/// The SQL is generated exactly as for main - so provider specifics such as SQLite's table rebuilds, which look tables up
/// in the migration's model, keep working - and every delimited identifier naming a table, index or constraint of the
/// migration is then replaced by its suffixed name. Raw SQL a migration carries is rewritten the same way.
/// </para>
/// <para>
/// Identifiers that already carry the suffix are left alone, so a table migrator that names its table with the suffix
/// itself is not suffixed twice.
/// </para>
/// </remarks>
public static class TableSuffixMigrationOperations
{
    static readonly string[] _derivedPrefixes = ["PK_", "ef_temp_"];

    /// <summary>
    /// Rewrite generated migration commands for the rehearsal or branch a context works for.
    /// </summary>
    /// <param name="commands">The commands generated for main.</param>
    /// <param name="operations">The operations the commands were generated from.</param>
    /// <param name="model">The optional <see cref="IModel"/> the operations were generated against.</param>
    /// <param name="dependencies">The <see cref="MigrationsSqlGeneratorDependencies"/> of the generator.</param>
    /// <returns>The commands against the suffixed tables; the same commands for main.</returns>
    public static IReadOnlyList<MigrationCommand> Rewrite(
        IReadOnlyList<MigrationCommand> commands,
        IReadOnlyList<MigrationOperation> operations,
        IModel? model,
        MigrationsSqlGeneratorDependencies dependencies)
    {
        var context = dependencies.CurrentContext.Context;
        var suffix = TableSuffixes.Of(context);
        if (suffix.IsNone)
        {
            return commands;
        }

        var provider = TableSuffixes.ProviderOf(context);
        var identifiers = Identifiers(operations, model, context.Model)
            .Where(_ => !TableSuffixes.Carries(_, suffix))
            .Distinct(StringComparer.Ordinal)
            .ToDictionary(_ => _, _ => TableSuffixes.Name(suffix, _, provider), StringComparer.Ordinal);

        return [.. commands.Select(command =>
        {
            var sql = Rewrite(command.CommandText, identifiers);
            if (string.Equals(sql, command.CommandText, StringComparison.Ordinal))
            {
                return command;
            }

            var rewritten = dependencies.CommandBuilderFactory.Create().Append(sql).Build();
            return new MigrationCommand(rewritten, context, dependencies.Logger, command.TransactionSuppressed);
        })];
    }

    /// <summary>
    /// Rewrite SQL from main's identifiers to the suffixed ones.
    /// </summary>
    /// <param name="sql">The SQL.</param>
    /// <param name="identifiers">Main's identifiers, by the suffixed name each gets.</param>
    /// <returns>The SQL naming the suffixed identifiers.</returns>
    public static string Rewrite(string sql, IReadOnlyDictionary<string, string> identifiers)
    {
        foreach (var (name, physical) in identifiers.OrderByDescending(_ => _.Key.Length))
        {
            sql = sql
                .Replace($"\"{name}\"", $"\"{physical}\"", StringComparison.Ordinal)
                .Replace($"[{name}]", $"[{physical}]", StringComparison.Ordinal)
                .Replace($"`{name}`", $"`{physical}`", StringComparison.Ordinal)
                .Replace($"'{name}'", $"'{physical}'", StringComparison.Ordinal);
        }

        return sql;
    }

    static HashSet<string> Identifiers(IReadOnlyList<MigrationOperation> operations, IModel? model, IModel contextModel)
    {
        var tables = new HashSet<string>(StringComparer.Ordinal);
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var operation in operations)
        {
            Collect(operation, tables, names);
        }

        foreach (var current in new[] { model, contextModel }.OfType<IModel>())
        {
            foreach (var entityType in current.GetEntityTypes())
            {
                if ((entityType.FindAnnotation(TableSuffixes.LogicalTableAnnotation)?.Value as string ?? entityType.GetTableName()) is { } table)
                {
                    tables.Add(table);
                }
            }
        }

        // Rebuilds and default constraint names derive from the table name.
        foreach (var table in tables)
        {
            names.Add(table);
            foreach (var prefix in _derivedPrefixes)
            {
                names.Add($"{prefix}{table}");
            }
        }

        return names;
    }

    static void Collect(MigrationOperation operation, HashSet<string> tables, HashSet<string> names)
    {
        switch (operation)
        {
            case CreateTableOperation create:
                tables.Add(create.Name);
                names.UnionWith(new[] { create.PrimaryKey?.Name }.Concat(create.UniqueConstraints.Select(_ => _.Name)).Concat(create.ForeignKeys.Select(_ => _.Name)).Concat(create.CheckConstraints.Select(_ => _.Name)).OfType<string>());
                break;
            case DropTableOperation drop:
                tables.Add(drop.Name);
                break;
            case RenameTableOperation rename:
                tables.Add(rename.Name);
                if (rename.NewName is not null)
                {
                    tables.Add(rename.NewName);
                }

                break;
            case CreateIndexOperation index:
                names.Add(index.Name);
                break;
            case DropIndexOperation index:
                names.Add(index.Name);
                break;
            case RenameIndexOperation index:
                names.Add(index.Name);
                names.Add(index.NewName);
                break;
            case AddPrimaryKeyOperation key:
                names.Add(key.Name);
                break;
            case DropPrimaryKeyOperation key:
                names.Add(key.Name);
                break;
            case AddUniqueConstraintOperation constraint:
                names.Add(constraint.Name);
                break;
            case DropUniqueConstraintOperation constraint:
                names.Add(constraint.Name);
                break;
            case AddForeignKeyOperation foreignKey:
                names.Add(foreignKey.Name);
                tables.Add(foreignKey.PrincipalTable);
                break;
            case DropForeignKeyOperation foreignKey:
                names.Add(foreignKey.Name);
                break;
            case AddCheckConstraintOperation check:
                names.Add(check.Name);
                break;
            case DropCheckConstraintOperation check:
                names.Add(check.Name);
                break;
        }

        if (operation is ITableMigrationOperation { Table: { } table })
        {
            tables.Add(table);
        }
    }
}
