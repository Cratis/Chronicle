// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ScheduledAppends.Migrations;

/// <summary>
/// Creates the table of the scheduled appends of a namespace.
/// </summary>
[DbContext(typeof(NamespaceDbContext))]
[Migration($"NS-{WellKnownTableNames.ScheduledAppends}-{nameof(v20_1_1)}")]
public class v20_1_1 : Migration
{
    /// <inheritdoc/>
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            WellKnownTableNames.ScheduledAppends,
            table => new
            {
                Id = table.StringColumn(migrationBuilder, maxLength: 64, nullable: false),
                EventSequence = table.StringColumn(migrationBuilder, maxLength: 64, nullable: false),
                EventSource = table.StringColumn(migrationBuilder, maxLength: 64, nullable: false),
                Revision = table.NumberColumn<long>(migrationBuilder, nullable: false),
                State = table.NumberColumn<int>(migrationBuilder, nullable: false),
                Due = table.NumberColumn<long>(migrationBuilder, nullable: false),
                NextAttempt = table.NumberColumn<long>(migrationBuilder, nullable: true),
                Expiry = table.NumberColumn<long>(migrationBuilder, nullable: true),
                EndedAt = table.NumberColumn<long>(migrationBuilder, nullable: true),
                Data = table.StringColumn(migrationBuilder, nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_ScheduledAppends", row => row.Id));
        migrationBuilder.CreateIndex("IX_ScheduledAppends_State_NextAttempt", WellKnownTableNames.ScheduledAppends, ["State", "NextAttempt"]);
        migrationBuilder.CreateIndex("IX_ScheduledAppends_State_Expiry", WellKnownTableNames.ScheduledAppends, ["State", "Expiry"]);
        migrationBuilder.CreateIndex("IX_ScheduledAppends_EventSequence_EventSource_Due", WellKnownTableNames.ScheduledAppends, ["EventSequence", "EventSource", "Due"]);
    }

    /// <inheritdoc/>
    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable(WellKnownTableNames.ScheduledAppends);
}
