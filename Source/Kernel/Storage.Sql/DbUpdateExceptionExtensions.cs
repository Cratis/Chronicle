// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql;

/// <summary>
/// Extension methods for classifying a <see cref="DbUpdateException"/>.
/// </summary>
public static class DbUpdateExceptionExtensions
{
    const int SqliteConstraint = 19;
    const int SqliteConstraintPrimaryKey = 1555;
    const int SqliteConstraintUnique = 2067;
    const int SqlServerUniqueConstraint = 2627;
    const int SqlServerUniqueIndex = 2601;

    /// <summary>
    /// Check whether the write failed because a row with the same unique or primary key already exists.
    /// </summary>
    /// <param name="exception">The <see cref="DbUpdateException"/> to classify.</param>
    /// <returns>True if it is a unique or primary key violation on any supported provider; false otherwise.</returns>
    /// <remarks>
    /// Only this outcome means "someone else wrote it first". Every other write failure — a full disk, a lost
    /// connection, a violated check constraint — means nothing was written, and must not be mistaken for a lost race.
    /// </remarks>
    public static bool IsUniqueViolation(this DbUpdateException exception) => exception.InnerException switch
    {
        PostgresException postgres => postgres.SqlState == PostgresErrorCodes.UniqueViolation,
        SqliteException sqlite => sqlite.SqliteErrorCode == SqliteConstraint && sqlite.SqliteExtendedErrorCode is SqliteConstraintPrimaryKey or SqliteConstraintUnique,
        SqlException sqlServer => sqlServer.Number is SqlServerUniqueConstraint or SqlServerUniqueIndex,
        _ => false
    };

    /// <summary>Identifies an event table's sequence-number key violation, or returns null if SQL Server did not identify the key.</summary>
    /// <param name="exception">The rejected write.</param>
    /// <param name="tableName">The event sequence table name.</param>
    /// <returns>True for the sequence key, false for another rejection, or null for an unnamed SQL Server violation.</returns>
    internal static bool? IsSequenceNumberUniqueViolation(this DbUpdateException exception, string tableName)
    {
        if (!exception.IsUniqueViolation()) return false;

        var primaryKey = $"PK_{tableName}";
        return exception.InnerException switch
        {
            PostgresException postgres => postgres.ConstraintName == PostgresIdentifier(primaryKey) && postgres.TableName == PostgresIdentifier(tableName),
            SqliteException sqlite => sqlite.Message == $"SQLite Error 19: 'UNIQUE constraint failed: {tableName}.SequenceNumber'.",
            SqlException sqlServer => IsSqlServerSequenceNumberUniqueViolation(sqlServer.Number, sqlServer.Errors[0].Message, tableName),
            _ => false
        };
    }

    /// <summary>Identifies the sequence key from a SQL Server duplicate-key message.</summary>
    /// <param name="number">The SQL Server error number.</param>
    /// <param name="message">The primary SQL Server error message.</param>
    /// <param name="tableName">The event sequence table name.</param>
    /// <returns>True for the sequence key, false for another rejection, or null when localized.</returns>
    internal static bool? IsSqlServerSequenceNumberUniqueViolation(int number, string message, string tableName)
    {
        // Examine only the identifiers before the duplicate key value, not the value itself.
        const string constraintPrefix = "Violation of ";
        const string indexPrefix = "Cannot insert duplicate key row in object ";
        var end = message.IndexOf(". The duplicate key value is", StringComparison.Ordinal);
        var identifiers = end >= 0 ? message.AsSpan(0, end) : message.AsSpan();
        if (number == SqlServerUniqueConstraint && identifiers.StartsWith(constraintPrefix, StringComparison.Ordinal))
        {
            return identifiers.StartsWith($"Violation of PRIMARY KEY constraint 'PK_{tableName}'. Cannot insert duplicate key in object '", StringComparison.Ordinal) &&
                identifiers.EndsWith($".{tableName}'", StringComparison.Ordinal);
        }
        if (number == SqlServerUniqueIndex && identifiers.StartsWith(indexPrefix, StringComparison.Ordinal))
        {
            return identifiers.EndsWith($".{tableName}' with unique index 'IX_{tableName}_SequenceNumber'", StringComparison.Ordinal);
        }

        // Server messages can be localized. Callers can check the affected slots for these cases.
        return number is SqlServerUniqueConstraint or SqlServerUniqueIndex ? null : false;
    }

    static string PostgresIdentifier(string name)
    {
        // PostgreSQL truncates identifiers to 63 UTF-8 bytes, without cutting a character in half.
        var bytes = 0;
        var length = 0;
        foreach (var rune in name.EnumerateRunes())
        {
            bytes += rune.Utf8SequenceLength;
            if (bytes > 63) return name[..length];
            length += rune.Utf16SequenceLength;
        }
        return name;
    }
}
