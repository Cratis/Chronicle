// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Occurrences;

/// <summary>
/// Creates the same infrastructure tables in each provider's application and namespace databases.
/// </summary>
internal static class OccurrenceTablesMigration
{
    const string ClaimOrderIndex = "IX_Occurrences_Trigger_State_ClaimOrder";
    const string LeaseExpiryIndex = "IX_Occurrences_State_Expiry";

    /// <summary>
    /// Creates the additive tables and indexes.
    /// </summary>
    /// <param name="builder">The migration builder.</param>
    public static void Up(MigrationBuilder builder)
    {
        builder.CreateTable(
            WellKnownTableNames.Occurrences,
            table => new
            {
                Id = table.StringColumn(builder, maxLength: 64, nullable: false),
                Trigger = table.StringColumn(builder, maxLength: 64, nullable: false),
                Schedule = table.StringColumn(builder, maxLength: 64, nullable: true),
                Data = table.StringColumn(builder, nullable: false),
                State = table.NumberColumn<int>(builder, nullable: false),
                Epoch = table.NumberColumn<long>(builder, nullable: false),
                Attempts = table.NumberColumn<int>(builder, nullable: false),
                Owner = table.StringColumn(builder, nullable: true),
                Expiry = table.NumberColumn<long>(builder, nullable: true),
                NextAttempt = table.NumberColumn<long>(builder, nullable: true),
                LastError = table.StringColumn(builder, nullable: true)
            },
            constraints: table => table.PrimaryKey("PK_Occurrences", row => row.Id));
        builder.CreateIndex("IX_Occurrences_Trigger_State", WellKnownTableNames.Occurrences, ["Trigger", "State"]);
        builder.CreateTable(
            WellKnownTableNames.OccurrenceClaimFences,
            table => new
            {
                Id = table.StringColumn(builder, maxLength: 64, nullable: false),
                Version = table.NumberColumn<long>(builder, nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_OccurrenceClaimFences", row => row.Id));
        builder.CreateTable(
            WellKnownTableNames.ScheduleDefinitions,
            table => new
            {
                Id = table.StringColumn(builder, maxLength: 64, nullable: false),
                Revision = table.NumberColumn<long>(builder, nullable: false),
                Data = table.StringColumn(builder, nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_ScheduleDefinitions", row => row.Id));
        builder.CreateTable(
            WellKnownTableNames.ScheduleCursors,
            table => new
            {
                Id = table.StringColumn(builder, maxLength: 64, nullable: false),
                Token = table.StringColumn(builder, nullable: false),
                LastMaterializedDue = table.NumberColumn<long>(builder, nullable: false),
                RegisteredRevision = table.NumberColumn<long>(builder, nullable: false),
                AppliedRevision = table.NumberColumn<long>(builder, nullable: false),
                Version = table.NumberColumn<long>(builder, nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_ScheduleCursors", row => row.Id));
        builder.CreateTable(
            WellKnownTableNames.SkippedRanges,
            table => new
            {
                Id = table.StringColumn(builder, maxLength: 64, nullable: false),
                Token = table.StringColumn(builder, maxLength: 64, nullable: false),
                Data = table.StringColumn(builder, nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_SkippedRanges", row => row.Id));
        builder.CreateIndex("IX_SkippedRanges_Token", WellKnownTableNames.SkippedRanges, "Token");
    }

    /// <summary>
    /// Creates effect receipts only in namespace storage.
    /// </summary>
    /// <param name="builder">The migration builder.</param>
    public static void UpReceipts(MigrationBuilder builder)
    {
        builder.CreateTable(
            WellKnownTableNames.EffectReceipts,
            table => new
            {
                Id = table.StringColumn(builder, maxLength: 64, nullable: false),
                Data = table.StringColumn(builder, nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_EffectReceipts", row => row.Id));
    }

    /// <summary>
    /// Indexes occurrences by state and lease expiry in both scopes.
    /// </summary>
    /// <param name="builder">The migration builder.</param>
    public static void AddLeaseExpiryIndex(MigrationBuilder builder) =>
        builder.CreateIndex(LeaseExpiryIndex, WellKnownTableNames.Occurrences, [nameof(OccurrenceEntry.State), nameof(OccurrenceEntry.Expiry)]);

    /// <summary>
    /// Removes the lease expiry index.
    /// </summary>
    /// <param name="builder">The migration builder.</param>
    public static void DropLeaseExpiryIndex(MigrationBuilder builder) =>
        builder.DropIndex(LeaseExpiryIndex, WellKnownTableNames.Occurrences);

    /// <summary>
    /// Adds the claim order and its index. Legacy rows remain null until the provider backfills them before claiming.
    /// </summary>
    /// <param name="builder">The migration builder.</param>
    public static void AddClaimOrder(MigrationBuilder builder)
    {
        builder.AddColumn<long>(nameof(OccurrenceEntry.ClaimOrder), WellKnownTableNames.Occurrences, nullable: true);
        builder.CreateIndex(ClaimOrderIndex, WellKnownTableNames.Occurrences, [nameof(OccurrenceEntry.Trigger), nameof(OccurrenceEntry.State), nameof(OccurrenceEntry.ClaimOrder)]);
    }

    /// <summary>
    /// Removes the claim order and its index.
    /// </summary>
    /// <param name="builder">The migration builder.</param>
    public static void DropClaimOrder(MigrationBuilder builder)
    {
        builder.DropIndex(ClaimOrderIndex, WellKnownTableNames.Occurrences);
        builder.DropColumn(nameof(OccurrenceEntry.ClaimOrder), WellKnownTableNames.Occurrences);
    }

    /// <summary>
    /// Removes only this migration's infrastructure tables.
    /// </summary>
    /// <param name="builder">The migration builder.</param>
    public static void Down(MigrationBuilder builder)
    {
        foreach (var table in new[] { WellKnownTableNames.SkippedRanges, WellKnownTableNames.ScheduleCursors, WellKnownTableNames.ScheduleDefinitions, WellKnownTableNames.OccurrenceClaimFences, WellKnownTableNames.Occurrences })
        {
            builder.DropTable(table);
        }
    }
}
