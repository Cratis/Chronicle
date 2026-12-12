// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;

/// <summary>
/// Compares the occurred time of SQLite events as instants.
/// </summary>
/// <remarks>
/// SQLite stores a <see cref="DateTimeOffset"/> as text with its offset, and EF Core cannot compare or order it.
/// Comparing the text would be wrong across offsets, and the occurred time can carry any offset a client supplied.
/// SQLite's julianday parses that text, applies the offset and resolves it to whole milliseconds, so the
/// stored format stays unchanged. The value for a parameter is computed here with the same arithmetic, which makes
/// equal instants compare equal.
/// </remarks>
public static class SqliteOccurred
{
    const long TicksPerMillisecond = TimeSpan.TicksPerMillisecond;
    const long JulianDayMillisecondsAtUnixEpoch = 210_866_760_000_000;
    const double MillisecondsPerDay = 86_400_000.0;

    /// <summary>
    /// Gets the Julian day of an instant, at millisecond resolution, as SQLite's julianday computes it.
    /// </summary>
    /// <param name="occurred">The occurred time.</param>
    /// <returns>The Julian day.</returns>
    public static double JulianDay(DateTimeOffset occurred)
    {
        var utcTicks = occurred.UtcTicks - DateTimeOffset.UnixEpoch.UtcTicks;
        var milliseconds = (utcTicks + (TicksPerMillisecond / 2)) / TicksPerMillisecond;
        return (milliseconds + JulianDayMillisecondsAtUnixEpoch) / MillisecondsPerDay;
    }

    /// <summary>
    /// Maps <see cref="JulianDay"/> to SQLite's julianday function.
    /// </summary>
    /// <param name="modelBuilder">The model builder of a SQLite context.</param>
    public static void Map(ModelBuilder modelBuilder) =>
        modelBuilder
            .HasDbFunction(typeof(SqliteOccurred).GetMethod(nameof(JulianDay))!)
            .HasTranslation(arguments => new SqlFunctionExpression(
                "julianday",
                arguments,
                nullable: true,
                argumentsPropagateNullability: [true],
                typeof(double),
                null));
}
