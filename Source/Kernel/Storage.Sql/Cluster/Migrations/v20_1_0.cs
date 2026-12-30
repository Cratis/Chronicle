// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cratis.Chronicle.Storage.Sql.Cluster.Migrations;

#pragma warning disable SA1600
[DbContext(typeof(ClusterDbContext))]
[Migration($"Cluster-{nameof(v20_1_0)}")]
public class v20_1_0 : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.CreateTable(
            name: WellKnownTableNames.Secrets,
            columns: table => new
            {
                Id = table.StringColumn(migrationBuilder, maxLength: 64, nullable: false),
                EventStore = table.StringColumn(migrationBuilder),
                Namespace = table.StringColumn(migrationBuilder),
                Name = table.StringColumn(migrationBuilder),
                ProtectedValue = table.StringColumn(migrationBuilder),
                Modified = table.DateTimeOffsetColumn(migrationBuilder),
            },
            constraints: table => table.PrimaryKey($"PK_{WellKnownTableNames.Secrets}", x => x.Id));

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable(WellKnownTableNames.Secrets);
}
