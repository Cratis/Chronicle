// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections.Migrations;

#pragma warning disable SA1600, SA1402, MA0048

[DbContext(typeof(NamespaceDbContext))]
[Migration($"NS-{WellKnownTableNames.ProjectionFutures}-{nameof(v19_208_2)}")]
public class v19_208_2 : Migration
{
    const string IndexName = $"IX_{WellKnownTableNames.ProjectionFutures}_ProjectionId_ParentKeyHash";

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddStringColumn(
            name: nameof(ProjectionFutureEntity.CanonicalParentKey),
            table: WellKnownTableNames.ProjectionFutures);
        var hashType = ActiveProvider switch
        {
            "Microsoft.EntityFrameworkCore.SqlServer" => "char(64)",
            "Npgsql.EntityFrameworkCore.PostgreSQL" => "character(64)",
            _ => "TEXT"
        };
        migrationBuilder.AddColumn<string>(
            name: nameof(ProjectionFutureEntity.ParentKeyHash),
            table: WellKnownTableNames.ProjectionFutures,
            type: hashType,
            unicode: false,
            maxLength: 64,
            nullable: true,
            fixedLength: true);
        migrationBuilder.CreateIndex(
            name: IndexName,
            table: WellKnownTableNames.ProjectionFutures,
            columns: [nameof(ProjectionFutureEntity.ProjectionId), nameof(ProjectionFutureEntity.ParentKeyHash)]);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(IndexName, WellKnownTableNames.ProjectionFutures);
        migrationBuilder.DropColumn(nameof(ProjectionFutureEntity.ParentKeyHash), WellKnownTableNames.ProjectionFutures);
        migrationBuilder.DropColumn(nameof(ProjectionFutureEntity.CanonicalParentKey), WellKnownTableNames.ProjectionFutures);
    }
}
