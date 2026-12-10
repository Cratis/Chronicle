// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cratis.Chronicle.Storage.Sql.Cluster.Migrations;

#pragma warning disable SA1600
[DbContext(typeof(ClusterDbContext))]
[Migration("Cluster-NamespaceDatabaseCreations-v19_112_0_3")]
public class v19_112_0_3 : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        var (keyType, collation) = ActiveProvider switch
        {
            "Microsoft.EntityFrameworkCore.SqlServer" => ("nvarchar(200)", "Latin1_General_100_BIN2"),
            "Npgsql.EntityFrameworkCore.PostgreSQL" => ("character varying(200)", "C"),
            _ => ("TEXT", "BINARY")
        };
        migrationBuilder.CreateTable(
            name: WellKnownTableNames.NamespaceDatabaseCreations,
            columns: table => new
            {
                EventStore = table.Column<string>(type: keyType, maxLength: 200, nullable: false, collation: collation),
                Namespace = table.Column<string>(type: keyType, maxLength: 200, nullable: false, collation: collation),
                PhysicalName = table.Column<string>(nullable: false),
                CreationId = table.Column<Guid>(nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_NamespaceDatabaseCreations", row => new { row.EventStore, row.Namespace }));
    }

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable(WellKnownTableNames.NamespaceDatabaseCreations);
}
