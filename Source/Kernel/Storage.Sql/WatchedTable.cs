// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Cratis.Chronicle.Storage.Sql;

/// <summary>
/// Represents a table a live query reads, and the connection to listen for changes to it on.
/// </summary>
/// <param name="ConnectionString">The connection string of the database holding the table.</param>
/// <param name="Schema">The schema of the table, or null for the connection's default schema.</param>
/// <param name="Table">The name of the table.</param>
internal sealed record WatchedTable(string ConnectionString, string? Schema, string Table)
{
    /// <summary>
    /// Gets the table an entity type is mapped to, when changes to it can be listened for.
    /// </summary>
    /// <param name="context">The context holding the connection.</param>
    /// <param name="entityType">The entity type of the table.</param>
    /// <returns>The table, or null when the provider has no change signal or the connection cannot be reused for listening.</returns>
    internal static WatchedTable? For(DbContext context, IEntityType entityType)
    {
        if (context.Database.GetDatabaseType() != DatabaseType.PostgreSql ||
            context.Database.GetConnectionString() is not { Length: > 0 } connectionString ||
            entityType.GetTableName() is not { } table)
        {
            return null;
        }

        return new(connectionString, entityType.GetSchema() ?? context.Model.GetDefaultSchema(), table);
    }
}
