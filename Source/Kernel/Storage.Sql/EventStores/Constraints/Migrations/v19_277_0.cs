// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Constraints.Migrations;

/// <summary>
/// Adds the constraint index rebuilds an event store owes.
/// </summary>
[DbContext(typeof(EventStoreDbContext))]
[Migration("ES-v19_277_0")]
public class v19_277_0 : Migration
{
    /// <inheritdoc/>
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.CreateTable(
        name: WellKnownTableNames.ConstraintReindexObligations,
        columns: table => new
        {
            Id = table.StringColumn(migrationBuilder, maxLength: 36, nullable: false),
            Constraints = table.StringColumn(migrationBuilder, nullable: false),
            Previous = table.StringColumn(migrationBuilder, nullable: false),
            Covered = table.StringColumn(migrationBuilder, nullable: false),
            Created = table.DateTimeOffsetColumn(migrationBuilder)
        },
        constraints: table => table.PrimaryKey("PK_ConstraintReindexObligations", row => row.Id));

    /// <inheritdoc/>
    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable(WellKnownTableNames.ConstraintReindexObligations);
}
