// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Branches.Migrations;

#nullable disable
#pragma warning disable SA1600, SA1402, MA0048

/// <summary>
/// Records pending storage removal in the branch catalog.
/// </summary>
[DbContext(typeof(NamespaceDbContext))]
[Migration($"NS-{nameof(v20_1_3)}")]
public class v20_1_3 : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "StorageRemovalPending",
            table: WellKnownTableNames.Branches,
            nullable: false,
            defaultValue: false);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "StorageRemovalPending", table: WellKnownTableNames.Branches);
    }
}
