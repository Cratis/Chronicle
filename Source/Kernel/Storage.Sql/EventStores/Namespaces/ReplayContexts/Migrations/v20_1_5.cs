// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReplayContexts.Migrations;

/// <summary>
/// Records the replay job that owns each newly established replay context.
/// </summary>
[DbContext(typeof(NamespaceDbContext))]
[Migration($"NS-{nameof(v20_1_5)}")]
public class v20_1_5 : Migration
{
    /// <inheritdoc/>
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddColumn<Guid>(name: nameof(ReplayContextEntry.ReplayJobId), table: WellKnownTableNames.ReplayContexts, nullable: true);

    /// <inheritdoc/>
    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn(name: nameof(ReplayContextEntry.ReplayJobId), table: WellKnownTableNames.ReplayContexts);
}
