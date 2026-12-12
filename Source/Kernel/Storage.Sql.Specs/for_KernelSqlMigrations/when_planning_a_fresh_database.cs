// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Chronicle.Storage.Sql.Cluster;
using Cratis.Chronicle.Storage.Sql.EventStores;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace Cratis.Chronicle.Storage.Sql.for_KernelSqlMigrations;

public partial class when_planning_a_fresh_database : Specification
{
    const string SqlServer = "Server=localhost;Database=MigrationOrderSpec;Integrated Security=True";
    const string PostgreSql = "Host=localhost;Database=MigrationOrderSpec";
    const string SqlIdentifier = """(?:\[[^\]]+\]|"[^"]+"|[a-zA-Z_][a-zA-Z0-9_]*)""";

    string[] _unexpectedIds;
    string[] _outOfOrderDependencies;

    void Because()
    {
        var plans = new[] { SqlServer, PostgreSql }.SelectMany(GetPlans).ToArray();
        _unexpectedIds = [.. plans.GroupBy(plan => plan.Provider).SelectMany(CheckIds)];
        _outOfOrderDependencies = [.. plans.SelectMany(CheckDependencies)];
    }

    [Fact] void should_use_version_first_ids_except_for_shipped_legacy_ids() => _unexpectedIds.ShouldEqual(Array.Empty<string>());
    [Fact] void should_create_referenced_tables_before_dependent_migrations() => _outOfOrderDependencies.ShouldEqual(Array.Empty<string>());

    static IEnumerable<MigrationPlan> GetPlans(string connectionString)
    {
        yield return GetPlan("Cluster", new ClusterDbContext(SpecDbContextOptions.Kernel<ClusterDbContext>(connectionString)));
        yield return GetPlan("ES", new EventStoreDbContext(SpecDbContextOptions.Kernel<EventStoreDbContext>(connectionString)));
        yield return GetPlan("NS", new NamespaceDbContext(SpecDbContextOptions.Kernel<NamespaceDbContext>(connectionString)));
    }

    static MigrationPlan GetPlan(string scope, DbContext context)
    {
        using var ownedContext = context;
        var provider = context.Database.ProviderName!;
        var assembly = context.GetService<IMigrationsAssembly>();

        // EF discovers the migrations. Chronicle's production migrators apply them in release order, not EF's lexical discovery order.
        var steps = assembly.Migrations.OrderBy(entry => entry.Key, MigrationReleaseOrder.Instance)
            .Select(entry => new MigrationStep(entry.Key, assembly.CreateMigration(entry.Value, provider).UpOperations))
            .ToArray();
        return new MigrationPlan(scope, provider, steps);
    }

    static IEnumerable<string> CheckIds(IGrouping<string, MigrationPlan> plans)
    {
        var nonconforming = plans.SelectMany(plan => plan.Steps.Where(step => !IsVersionFirst(plan.Scope, step.Id)))
            .Select(step => step.Id)
            .ToArray();
        return nonconforming.Except(ShippedLegacyMigrationIds.All, StringComparer.Ordinal).Select(id => $"{plans.Key}: unexpected ID {id}")
            .Concat(ShippedLegacyMigrationIds.All.Except(nonconforming, StringComparer.Ordinal).Select(id => $"{plans.Key}: missing shipped ID {id}"));
    }

    static bool IsVersionFirst(string scope, string id)
    {
        // A free-form suffix would prevent the production comparer from finding the release at the end of the ID.
        return id.StartsWith(scope, StringComparison.Ordinal) &&
            Version.IsMatch(id.AsSpan(scope.Length)) &&
            MigrationReleaseOrder.TryGetRelease(id, out _);
    }

    static IEnumerable<string> CheckDependencies(MigrationPlan plan)
    {
        var creators = new Dictionary<(string? Schema, string Table), int>();
        for (var index = 0; index < plan.Steps.Length; index++)
        {
            foreach (var table in plan.Steps[index].Operations.OfType<CreateTableOperation>())
            {
                creators.TryAdd((table.Schema, table.Name), index);
            }
        }

        for (var index = 0; index < plan.Steps.Length; index++)
        {
            var step = plan.Steps[index];
            foreach (var table in step.Operations.SelectMany(References).Distinct())
            {
                if (creators.TryGetValue(table, out var creator) && creator > index)
                {
                    var name = table.Schema is null ? table.Table : $"{table.Schema}.{table.Table}";
                    yield return $"{plan.Provider}: {step.Id} references {name} before {plan.Steps[creator].Id} creates it";
                }
            }
        }
    }

    static IEnumerable<(string? Schema, string Table)> References(MigrationOperation operation)
    {
        if (operation is ITableMigrationOperation target and not CreateTableOperation)
        {
            yield return (target.Schema, target.Table);
        }

        if (operation is AddForeignKeyOperation foreignKey)
        {
            yield return (foreignKey.PrincipalSchema, foreignKey.PrincipalTable);
        }
        else if (operation is CreateTableOperation create)
        {
            foreach (var key in create.ForeignKeys)
            {
                yield return (key.PrincipalSchema, key.PrincipalTable);
            }
        }
        else if (operation is SqlOperation sql)
        {
            // Best effort for common table references; raw SQL is not parsed or executed.
            foreach (Match match in SqlTableReference.Matches(sql.Sql))
            {
                var schema = match.Groups["schema"];
                yield return (schema.Success ? Unquote(schema.Value) : null, Unquote(match.Groups["table"].Value));
            }
        }
    }

    static string Unquote(string identifier) => identifier[0] is '[' or '"' ? identifier[1..^1] : identifier;

    [GeneratedRegex(@"\A-v[0-9]+_[0-9]+_[0-9]+\z", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex Version { get; }

    [GeneratedRegex(
        $@"\b(?:ALTER\s+TABLE|DROP\s+TABLE(?:\s+IF\s+EXISTS)?|TRUNCATE\s+TABLE|INSERT\s+INTO|UPDATE|FROM|JOIN|REFERENCES|CREATE\s+(?:UNIQUE\s+)?INDEX\s+{SqlIdentifier}\s+ON)\s+(?:(?<schema>{SqlIdentifier})\s*\.\s*)?(?<table>{SqlIdentifier})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        1000)]
    private static partial Regex SqlTableReference { get; }

    sealed record MigrationPlan(string Scope, string Provider, MigrationStep[] Steps);
    sealed record MigrationStep(string Id, IReadOnlyList<MigrationOperation> Operations);
}
