// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cratis.Chronicle.Storage.Sql.Cluster.Migrations;

#pragma warning disable SA1600
[DbContext(typeof(ClusterDbContext))]
[Migration($"Cluster-{nameof(v20_1_2)}")]
public class v20_1_2 : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.CreateTable(
        name: WellKnownTableNames.FederationPendingKeys,
        columns: table => new
        {
            Id = table.StringColumn(migrationBuilder, maxLength: 200, nullable: false),
            Reason = table.StringColumn(migrationBuilder, nullable: false),
            StagedAt = table.DateTimeOffsetColumn(migrationBuilder),
            StagingId = table.StringColumn(migrationBuilder, nullable: false),
            ProtectedPrivateKey = table.StringColumn(migrationBuilder, nullable: false),
            IdentitySerial = table.StringColumn(migrationBuilder, nullable: true),
            OperationId = table.StringColumn(migrationBuilder, nullable: true),
            LeaseUntil = table.DateTimeOffsetColumn(migrationBuilder, nullable: true)
        },
        constraints: table => table.PrimaryKey($"PK_{WellKnownTableNames.FederationPendingKeys}", row => row.Id));

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable(name: WellKnownTableNames.FederationPendingKeys);
}
