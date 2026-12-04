// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections.Migrations;

#pragma warning disable SA1600, SA1402, MA0048

[DbContext(typeof(NamespaceDbContext))]
[Migration($"NS-{WellKnownTableNames.ProjectionFutures}-{nameof(v19_210_1)}")]
public class v19_210_1 : Migration
{
    const string IndexName = $"IX_{WellKnownTableNames.ProjectionFutures}_ProjectionId_State";

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: nameof(ProjectionFutureEntity.State),
            table: WellKnownTableNames.ProjectionFutures,
            nullable: true);
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: nameof(ProjectionFutureEntity.ParkedAt),
            table: WellKnownTableNames.ProjectionFutures,
            nullable: true);
        migrationBuilder.AddStringColumn(
            name: nameof(ProjectionFutureEntity.ParkReason),
            table: WellKnownTableNames.ProjectionFutures);
        migrationBuilder.CreateIndex(
            name: IndexName,
            table: WellKnownTableNames.ProjectionFutures,
            columns: [nameof(ProjectionFutureEntity.ProjectionId), nameof(ProjectionFutureEntity.State)]);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(IndexName, WellKnownTableNames.ProjectionFutures);
        migrationBuilder.DropColumn(nameof(ProjectionFutureEntity.ParkReason), WellKnownTableNames.ProjectionFutures);
        migrationBuilder.DropColumn(nameof(ProjectionFutureEntity.ParkedAt), WellKnownTableNames.ProjectionFutures);
        migrationBuilder.DropColumn(nameof(ProjectionFutureEntity.State), WellKnownTableNames.ProjectionFutures);
    }
}
