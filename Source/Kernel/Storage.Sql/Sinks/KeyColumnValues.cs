// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using static Cratis.Chronicle.Storage.Sql.Sinks.JsonColumnCoercion;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <summary>
/// Converts read model keys to and from the key column, so that a write and a lookup give the database the same value.
/// </summary>
internal static class KeyColumnValues
{
    /// <summary>
    /// Get the value to give the database for the key column.
    /// </summary>
    /// <param name="column">The key column.</param>
    /// <param name="value">The key value, typed or as text.</param>
    /// <param name="databaseType">The type of database, or null when matching in memory.</param>
    /// <returns>The value in the type of the column, or the value as given when it cannot be converted.</returns>
    internal static object? For(ProjectedColumn column, object? value, DatabaseType? databaseType)
    {
        var coerced = CoerceForColumn(column, value);
        if (column.ClrType == typeof(string))
        {
            // A value without a text form of its own, such as a byte array, stays as it is and is refused when it is stored.
            // Its type name as text would give different keys the same row.
            return coerced is IFormattable ? FormatText(coerced) : coerced;
        }

        if (databaseType != DatabaseType.PostgreSql)
        {
            return coerced;
        }

        // Npgsql only accepts UTC for timestamps with time zone, which is what EF Core sends.
        return coerced switch
        {
            DateTimeOffset dateTimeOffset => dateTimeOffset.ToUniversalTime(),
            DateTime { Kind: DateTimeKind.Unspecified } dateTime => DateTime.SpecifyKind(dateTime, DateTimeKind.Utc),
            DateTime dateTime => dateTime.ToUniversalTime(),
            _ => coerced
        };
    }

    /// <summary>
    /// Get the text of a key that <see cref="For"/> turns back into the same value.
    /// </summary>
    /// <param name="column">The key column, or null when there is none.</param>
    /// <param name="value">The key value.</param>
    /// <returns>The text of the key.</returns>
    internal static string ToText(ProjectedColumn? column, object value)
    {
        if (column is null)
        {
            return value.ToString() ?? string.Empty;
        }

        // Take the text of the value that is written. A float in a double column, for example, has other digits there.
        return FormatText(CoerceForColumn(column, value)) ?? string.Empty;
    }

    static string? FormatText(object? coerced) => coerced switch
    {
        TimeOnly time => time.ToString("O", CultureInfo.InvariantCulture),
        DateOnly date => date.ToString("O", CultureInfo.InvariantCulture),
        DateTime dateTime => dateTime.ToString("O", CultureInfo.InvariantCulture),
        DateTimeOffset dateTimeOffset => dateTimeOffset.ToString("O", CultureInfo.InvariantCulture),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => Convert.ToString(coerced, CultureInfo.InvariantCulture)
    };
}
