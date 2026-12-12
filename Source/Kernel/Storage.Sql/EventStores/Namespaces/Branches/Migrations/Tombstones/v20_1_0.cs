// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Branches.Migrations.Tombstones;

#nullable disable
#pragma warning disable SA1600, SA1402, MA0048

[DbContext(typeof(NamespaceDbContext))]
[Migration($"NS-{WellKnownTableNames.BranchTombstones}-{nameof(v20_1_0)}")]
public class v20_1_0 : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: WellKnownTableNames.BranchTombstones,
            columns: table => new
            {
                Suffix = table.StringColumn(migrationBuilder, maxLength: 64, nullable: false),
                Container = table.StringColumn(migrationBuilder, maxLength: 200, nullable: false),
                KeyHash = table.StringColumn(migrationBuilder, maxLength: 64, nullable: false),
                Key = table.StringColumn(migrationBuilder, nullable: false)
            },
            constraints: table => table.PrimaryKey(
                $"PK_{WellKnownTableNames.BranchTombstones}",
                x => new { x.Suffix, x.Container, x.KeyHash }));
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: WellKnownTableNames.BranchTombstones);
    }
}
