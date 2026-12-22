// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Storage.Sql;

/// <summary>
/// Log messages for <see cref="Database"/>.
/// </summary>
internal static partial class DatabaseLogging
{
    [LoggerMessage(LogLevel.Warning, "Encryption key identifiers stored before exact comparison are awaiting review: {Count} rows in EncryptionKeyIdentifierReviews. See the compliance storage documentation")]
    internal static partial void IdentifiersAwaitingReview(ILogger logger, int count);

    [LoggerMessage(LogLevel.Warning, "Waiting for SQLite migration lock {LockTable} on database file {DatabaseFile}")]
    internal static partial void WaitingForSqliteMigrationLock(ILogger logger, string lockTable, string databaseFile);

    [LoggerMessage(LogLevel.Warning, "Could not release SQLite migration lock {LockTable} on database file {DatabaseFile}")]
    internal static partial void CouldNotReleaseSqliteMigrationLock(ILogger logger, string lockTable, string databaseFile, Exception exception);
}
