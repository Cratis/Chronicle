// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.ScheduledAppends;

/// <summary>
/// Maps the scheduled append table of a namespace.
/// </summary>
public static class ScheduledAppendModel
{
    /// <summary>
    /// Maps the table on a context.
    /// </summary>
    /// <param name="builder">The model builder.</param>
    public static void Configure(ModelBuilder builder) =>
        builder.Entity<ScheduledAppendEntry>(entity =>
        {
            entity.ToTable(WellKnownTableNames.ScheduledAppends);
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Id).HasMaxLength(64).ValueGeneratedNever();
            entity.Property(row => row.EventSequence).HasMaxLength(64);
            entity.Property(row => row.EventSource).HasMaxLength(64);
            entity.HasIndex(row => new { row.State, row.NextAttempt });
            entity.HasIndex(row => new { row.State, row.Expiry });
            entity.HasIndex(row => new { row.EventSequence, row.EventSource, row.Due });
        });
}
