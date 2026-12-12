// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore.Json;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers.Migrations;

/// <summary>
/// Adds a nullable JSON column for an observer's in-flight partitions. Legacy rows are not backfilled, and older kernels ignore the column.
/// </summary>
[DbContext(typeof(NamespaceDbContext))]
[Migration($"NS-{WellKnownTableNames.Observers}-{nameof(v20_0_9)}")]
public class v20_0_9 : Migration
{
    const string Column = "InFlightPartitions";

    /// <inheritdoc/>
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        if (ActiveProvider == "Npgsql.EntityFrameworkCore.PostgreSQL")
        {
            // Native jsonb validates the value itself. Arc's AddJsonColumn generator joins
            // its auxiliary CHECK and CREATE INDEX without a statement separator.
            migrationBuilder.AddColumn<string>(name: Column, table: WellKnownTableNames.Observers, type: "jsonb", nullable: true);
            return;
        }

        migrationBuilder.AddJsonColumn<string>(name: Column, table: WellKnownTableNames.Observers);
        migrationBuilder.Operations.OfType<AddColumnOperation>().Single(column => column.Name == Column).IsNullable = true;
    }

    /// <inheritdoc/>
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        if (ActiveProvider == "Microsoft.EntityFrameworkCore.SqlServer")
        {
            migrationBuilder.DropCheckConstraint(name: $"CK_Observers_{Column}_IsJson", table: WellKnownTableNames.Observers);
        }

        migrationBuilder.DropColumn(name: Column, table: WellKnownTableNames.Observers);
    }
}
