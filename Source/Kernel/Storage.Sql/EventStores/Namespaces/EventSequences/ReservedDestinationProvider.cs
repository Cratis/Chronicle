// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;

/// <summary>
/// Identifies the SQL dialect a reserved destination query is written for.
/// </summary>
internal enum ReservedDestinationProvider
{
    /// <summary>Microsoft SQL Server.</summary>
    SqlServer = 0,

    /// <summary>PostgreSQL.</summary>
    PostgreSql = 1,

    /// <summary>SQLite.</summary>
    Sqlite = 2
}
