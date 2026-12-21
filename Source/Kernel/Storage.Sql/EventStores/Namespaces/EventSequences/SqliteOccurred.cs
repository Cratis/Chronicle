// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;

/// <summary>
/// Compares the occurred time of SQLite events as instants.
/// </summary>
/// <remarks>
/// SQLite stores a <see cref="DateTimeOffset"/> as text with its offset, and EF Core cannot compare or order it.
/// Comparing the text would be wrong across offsets, and the occurred time can carry any offset a client supplied.
/// SQLite's julianday parses that text, applies the offset and resolves it to whole milliseconds, so the
/// stored format stays unchanged. The value for a parameter is computed here with the same arithmetic, which makes
/// equal instants compare equal. Histogram functions drop fractional seconds before normalizing the offset
/// so SQLite's millisecond rounding cannot cross a bucket boundary.
/// </remarks>
public static class SqliteOccurred
{
    const long TicksPerMillisecond = TimeSpan.TicksPerMillisecond;
    const long JulianDayMillisecondsAtUnixEpoch = 210_866_760_000_000;
    const double MillisecondsPerDay = 86_400_000.0;

    static readonly LongTypeMapping _integer = new("INTEGER");
    static readonly IntTypeMapping _integerArgument = new("INTEGER");
    static readonly StringTypeMapping _text = new("TEXT", DbType.String);

    /// <summary>
    /// Gets the Julian day of an instant, at millisecond resolution, as SQLite's julianday computes it.
    /// </summary>
    /// <param name="occurred">The occurred time.</param>
    /// <returns>The Julian day.</returns>
    public static double JulianDay(DateTimeOffset occurred)
    {
        var utcTicks = occurred.UtcTicks - DateTimeOffset.UnixEpoch.UtcTicks;

        // SQLite rounds half a millisecond up on both sides of the epoch, so round down rather than toward zero.
        var halfUp = utcTicks + (TicksPerMillisecond / 2);
        var milliseconds = (halfUp / TicksPerMillisecond) - (halfUp % TicksPerMillisecond < 0 ? 1 : 0);
        return (milliseconds + JulianDayMillisecondsAtUnixEpoch) / MillisecondsPerDay;
    }

    /// <summary>
    /// Gets the number of whole seconds since the Unix epoch.
    /// </summary>
    /// <param name="occurred">The occurred time.</param>
    /// <returns>The Unix timestamp in seconds, rounded down.</returns>
    public static long UnixSeconds(DateTimeOffset occurred) => occurred.ToUnixTimeSeconds();

    /// <summary>
    /// Gets the year of an instant in UTC.
    /// </summary>
    /// <param name="occurred">The occurred time.</param>
    /// <returns>The UTC year.</returns>
    public static long UtcYear(DateTimeOffset occurred) => occurred.UtcDateTime.Year;

    /// <summary>
    /// Gets the month of an instant in UTC.
    /// </summary>
    /// <param name="occurred">The occurred time.</param>
    /// <returns>The UTC month, from 1 to 12.</returns>
    public static long UtcMonth(DateTimeOffset occurred) => occurred.UtcDateTime.Month;

    /// <summary>
    /// Maps the occurred time functions to SQLite's julianday and strftime functions.
    /// </summary>
    /// <param name="modelBuilder">The model builder of a SQLite context.</param>
    public static void Map(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasDbFunction(typeof(SqliteOccurred).GetMethod(nameof(JulianDay))!)
            .HasTranslation(arguments => new SqlFunctionExpression(
                "julianday",
                arguments,
                nullable: true,
                argumentsPropagateNullability: [true],
                typeof(double),
                null));

        MapStrftime(modelBuilder, nameof(UnixSeconds), "%s");
        MapStrftime(modelBuilder, nameof(UtcYear), "%Y");
        MapStrftime(modelBuilder, nameof(UtcMonth), "%m");
    }

    static void MapStrftime(ModelBuilder modelBuilder, string method, string format) =>
        modelBuilder.HasDbFunction(typeof(SqliteOccurred).GetMethod(method)!)
            .HasTranslation(arguments => Strftime(format, arguments[0]));

    static SqlUnaryExpression Strftime(string format, SqlExpression occurred)
    {
        // Keep the whole seconds and the stored ±HH:MM offset, omitting the fraction between them.
        var wholeSeconds = Substring([occurred, IntegerArgument(1), IntegerArgument(19)]);
        var offset = Substring([occurred, IntegerArgument(-6)]);
        var timestamp = new SqlBinaryExpression(ExpressionType.Add, wholeSeconds, offset, typeof(string), _text);
        var formatted = new SqlFunctionExpression(
            "strftime",
            [new SqlConstantExpression(format, typeof(string), _text), timestamp],
            nullable: true,
            argumentsPropagateNullability: [false, true],
            typeof(string),
            _text);

        return new SqlUnaryExpression(ExpressionType.Convert, formatted, typeof(long), _integer);
    }

    static SqlFunctionExpression Substring(SqlExpression[] arguments) =>
        new("substr", arguments, nullable: true, argumentsPropagateNullability: arguments.Select(_ => true), typeof(string), _text);

    static SqlConstantExpression IntegerArgument(int value) => new(value, typeof(int), _integerArgument);
}
