// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.EventStores.Occurrences;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Occurrences.Migrations;

/// <summary>
/// Indexes lease expiry for namespace-scoped occurrences.
/// </summary>
[DbContext(typeof(NamespaceDbContext))]
[Migration($"NS-{WellKnownTableNames.Occurrences}-{nameof(v20_0_6)}")]
public class v20_0_6 : Migration
{
    /// <inheritdoc/>
    protected override void Up(MigrationBuilder migrationBuilder) => OccurrenceTablesMigration.AddLeaseExpiryIndex(migrationBuilder);

    /// <inheritdoc/>
    protected override void Down(MigrationBuilder migrationBuilder) => OccurrenceTablesMigration.DropLeaseExpiryIndex(migrationBuilder);
}
