// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore.Concepts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Cratis.Chronicle.Storage.Sql.Branches;

/// <summary>
/// Represents a model customizer that names every table of a context with the suffix of the rehearsal or branch it works for.
/// </summary>
/// <remarks>
/// It customizes the model as <see cref="ConceptAsModelCustomizer"/> does, which it replaces, and then renames.
/// </remarks>
/// <param name="dependencies">The <see cref="ModelCustomizerDependencies"/>.</param>
public class TableSuffixModelCustomizer(ModelCustomizerDependencies dependencies) : ConceptAsModelCustomizer(dependencies)
{
    /// <inheritdoc/>
    public override void Customize(ModelBuilder modelBuilder, DbContext context)
    {
        base.Customize(modelBuilder, context);
        var suffix = TableSuffixes.Of(context);
        if (suffix.IsNone)
        {
            return;
        }

        var provider = TableSuffixes.ProviderOf(context);
        foreach (var entityType in modelBuilder.Model.GetEntityTypes().Where(_ => _.GetTableName() is not null && _.GetViewName() is null))
        {
            var table = entityType.GetTableName()!;
            entityType.SetAnnotation(TableSuffixes.LogicalTableAnnotation, table);
            entityType.SetTableName(TableSuffixes.Name(suffix, table, provider));
            foreach (var index in entityType.GetIndexes())
            {
                index.SetDatabaseName(TableSuffixes.Name(suffix, index.GetDatabaseName() ?? $"IX_{table}_{string.Join('_', index.Properties.Select(_ => _.Name))}", provider));
            }

            foreach (var key in entityType.GetKeys())
            {
                key.SetName(TableSuffixes.Name(suffix, key.GetName() ?? $"{(key.IsPrimaryKey() ? "PK" : "AK")}_{table}", provider));
            }

            foreach (var foreignKey in entityType.GetForeignKeys())
            {
                foreignKey.SetConstraintName(TableSuffixes.Name(suffix, foreignKey.GetConstraintName() ?? $"FK_{table}", provider));
            }
        }
    }
}
