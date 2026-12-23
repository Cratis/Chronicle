// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections.Migrations;

/// <summary>
/// Records the event sequence that a projection future stored as a reference was read from.
/// </summary>
[DbContext(typeof(NamespaceDbContext))]
[Migration($"NS-{nameof(v20_1_7)}")]
public class v20_1_7 : Migration
{
    /// <inheritdoc/>
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddStringColumn(name: nameof(ProjectionFutureEntity.EventSequenceId), table: WellKnownTableNames.ProjectionFutures);

    /// <inheritdoc/>
    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn(name: nameof(ProjectionFutureEntity.EventSequenceId), table: WellKnownTableNames.ProjectionFutures);
}
