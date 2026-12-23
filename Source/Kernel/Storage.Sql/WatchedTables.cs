// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql;

/// <summary>
/// Helpers for naming the table a live query reads.
/// </summary>
internal static class WatchedTables
{
    /// <summary>
    /// Resolves the table behind a set of a context, at the moment a live query starts.
    /// </summary>
    /// <param name="open">Opens the scope the live query reads in.</param>
    /// <param name="set">Gets the set the live query reads.</param>
    /// <typeparam name="TContext">The type of the context.</typeparam>
    /// <typeparam name="TRow">The type of the rows of the table.</typeparam>
    /// <returns>The resolver.</returns>
    internal static ResolveWatchedTable Of<TContext, TRow>(Func<Task<DbContextScope<TContext>>> open, Func<TContext, DbSet<TRow>> set)
        where TContext : DbContext
        where TRow : class => async () =>
    {
        await using var scope = await open();
        return WatchedTable.For(scope.DbContext, set(scope.DbContext).EntityType);
    };
}
