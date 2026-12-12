// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.EntityFrameworkCore.Update;

namespace Cratis.Chronicle.Storage.Sql.Branches;

/// <summary>
/// Represents the SqlServer migrations SQL generator for a rehearsal or branch: it generates the SQL main's
/// migrations have and rewrites it against the suffixed tables (<see cref="TableSuffixMigrationOperations"/>).
/// </summary>
/// <param name="dependencies">The <see cref="MigrationsSqlGeneratorDependencies"/>.</param>
/// <param name="commandBatchPreparer">The <see cref="ICommandBatchPreparer"/>.</param>
public class TableSuffixMigrationsSqlGeneratorForSqlServer(MigrationsSqlGeneratorDependencies dependencies, ICommandBatchPreparer commandBatchPreparer)
    : MigrationsSqlGeneratorForSqlServer(dependencies, commandBatchPreparer)
{
    /// <inheritdoc/>
    public override IReadOnlyList<MigrationCommand> Generate(IReadOnlyList<MigrationOperation> operations, IModel? model = null, MigrationsSqlGenerationOptions options = MigrationsSqlGenerationOptions.Default) =>
        TableSuffixMigrationOperations.Rewrite(base.Generate(operations, model, options), operations, model, Dependencies);
}
