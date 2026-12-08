// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers.Migrations;

/// <summary>Adds the recorded reason for an observer's quarantine.</summary>
[DbContext(typeof(NamespaceDbContext))]
[Migration($"NS-{WellKnownTableNames.Observers}-{nameof(v20_0_7)}")]
public class v20_0_7 : Migration
{
    /// <inheritdoc/>
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(name: nameof(ObserverState.QuarantineReason), table: WellKnownTableNames.Observers, nullable: true);
        migrationBuilder.AddColumn<Guid>(name: nameof(ObserverState.QuarantineReasonEpisodeId), table: WellKnownTableNames.Observers, nullable: true);
    }

    /// <inheritdoc/>
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: nameof(ObserverState.QuarantineReasonEpisodeId), table: WellKnownTableNames.Observers);
        migrationBuilder.DropColumn(name: nameof(ObserverState.QuarantineReason), table: WellKnownTableNames.Observers);
    }
}
