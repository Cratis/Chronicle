// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cratis.Chronicle.Storage.Sql.EventStores.ReadModels.Migrations;

#nullable disable
#pragma warning disable SA1600, SA1402, MA0048

[DbContext(typeof(EventStoreDbContext))]
[Migration($"ES-{nameof(v20_1_8)}")]
public class v20_1_8 : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.AddColumn<string>(
        name: nameof(ReadModelDefinition.SinkExternalServiceJson), table: WellKnownTableNames.ReadModelDefinitions, nullable: false, defaultValue: string.Empty);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropColumn(
        name: nameof(ReadModelDefinition.SinkExternalServiceJson), table: WellKnownTableNames.ReadModelDefinitions);
}
