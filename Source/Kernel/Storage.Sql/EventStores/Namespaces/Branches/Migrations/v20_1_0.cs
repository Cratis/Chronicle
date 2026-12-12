// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Cratis.Arc.EntityFrameworkCore.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Branches.Migrations;

#nullable disable
#pragma warning disable SA1600, SA1402, MA0048

/// <summary>
/// Creates the branch catalog table.
/// </summary>
/// <remarks>
/// Named BranchCatalog rather than after the table: "NS-Branches" and "NS-BranchTombstones" sort differently with and
/// without regard to case, so migrations would be applied in a different order than the history lists them.
/// </remarks>
[DbContext(typeof(NamespaceDbContext))]
[Migration($"NS-BranchCatalog-{nameof(v20_1_0)}")]
public class v20_1_0 : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: WellKnownTableNames.Branches,
            columns: table => new
            {
                NameKey = table.StringColumn(migrationBuilder, maxLength: 100, nullable: false),
                BranchId = table.StringColumn(migrationBuilder, maxLength: 200, nullable: false),
                Name = table.StringColumn(migrationBuilder, maxLength: 100, nullable: false),
                Kind = table.NumberColumn<int>(migrationBuilder, nullable: false),
                Origin = table.StringColumn(migrationBuilder, maxLength: 100, nullable: false),
                ForkPoint = table.NumberColumn<long>(migrationBuilder, nullable: false),
                MainForkPoint = table.NumberColumn<long>(migrationBuilder, nullable: false),
                TagsJson = table.JsonColumn<string>(migrationBuilder),
                LeaseDurationTicks = table.NumberColumn<long>(migrationBuilder, nullable: true),
                LeaseGracePeriodTicks = table.NumberColumn<long>(migrationBuilder, nullable: true),
                Status = table.NumberColumn<int>(migrationBuilder, nullable: false),
                Suffix = table.StringColumn(migrationBuilder, maxLength: 64, nullable: false),
                Started = table.Column<DateTimeOffset>(nullable: false),
                LeaseExpires = table.Column<DateTimeOffset>(nullable: true),
                LastChanged = table.Column<DateTimeOffset>(nullable: false),
                AllowMerge = table.Column<bool>(nullable: false)
            },
            constraints: table => table.PrimaryKey(
                $"PK_{WellKnownTableNames.Branches}",
                x => new { x.NameKey, x.BranchId }));

        migrationBuilder.CreateIndex(
            name: $"IX_{WellKnownTableNames.Branches}_NameKey_Status",
            table: WellKnownTableNames.Branches,
            columns: ["NameKey", "Status"]);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: WellKnownTableNames.Branches);
    }
}
