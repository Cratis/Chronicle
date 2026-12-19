// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Projections.Migrations;

/// <summary>
/// Adds the recorded registrant of each projection, without modifying existing definitions.
/// </summary>
[DbContext(typeof(EventStoreDbContext))]
[Migration("ES-v19_262_0")]
public class v19_262_0_ProjectionRegistrants : Migration
{
    /// <inheritdoc/>
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.CreateTable(
        name: WellKnownTableNames.ProjectionRegistrants,
        columns: table => new
        {
            Id = table.StringColumn(migrationBuilder, maxLength: 200, nullable: false),
            Registrant = table.StringColumn(migrationBuilder, nullable: false)
        },
        constraints: table => table.PrimaryKey("PK_ProjectionRegistrants", row => row.Id));

    /// <inheritdoc/>
    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable(WellKnownTableNames.ProjectionRegistrants);
}
