// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Linq.Expressions;
using Cratis.Chronicle.Concepts.Events;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;

internal static partial class ExactIdentifiers
{
    /// <summary>
    /// Narrows a query to an exact event type identifier.
    /// </summary>
    /// <typeparam name="TEntity">The entity queried.</typeparam>
    /// <param name="query">The query to narrow.</param>
    /// <param name="context">The context the query runs on.</param>
    /// <param name="column">Selects the event type identifier.</param>
    /// <param name="id">The identifier to match.</param>
    /// <returns>The narrowed query.</returns>
    internal static IQueryable<TEntity> WhereExact<TEntity>(this IQueryable<TEntity> query, DbContext context, Expression<Func<TEntity, EventTypeId>> column, EventTypeId id) =>
        query.WhereExact(context, column, id, id.Value);

    /// <summary>
    /// Narrows a query to exact matches for a set of event type identifiers.
    /// </summary>
    /// <typeparam name="TEntity">The entity queried.</typeparam>
    /// <param name="query">The query to narrow.</param>
    /// <param name="context">The context the query runs on.</param>
    /// <param name="column">Selects the event type identifier.</param>
    /// <param name="ids">The identifiers to match.</param>
    /// <returns>The narrowed query.</returns>
    internal static IQueryable<TEntity> WhereExactEventTypes<TEntity>(this IQueryable<TEntity> query, DbContext context, Expression<Func<TEntity, EventTypeId>> column, List<EventTypeId> ids)
    {
        if (ids.Count == 0)
        {
            return query.Where(_ => false);
        }

        Expression<Func<EventTypeId, bool>> contains = id => ids.Contains(id);
        var narrowed = query.Where(Expression.Lambda<Func<TEntity, bool>>(Expression.Invoke(contains, column.Body), column.Parameters));
        if (!context.Database.IsSqlServer())
        {
            return narrowed;
        }

        // Pair the byte length with its own BIN2 membership check. An independent length check
        // would accept a padded alias if some other requested identifier happened to have that length.
        var matches = ids.GroupBy(id => id.Value.Length * BytesPerCharacter)
            .Select(group => Expression.Invoke(MatchesEventTypesOfLength(group.Key, [.. group]), column.Body))
            .Cast<Expression>()
            .Aggregate(Expression.OrElse);
        return narrowed.Where(Expression.Lambda<Func<TEntity, bool>>(matches, column.Parameters));
    }

    /// <summary>
    /// Groups sequence entries without merging collation-equal type identifiers.
    /// </summary>
    /// <param name="query">The entries to group.</param>
    /// <param name="context">The context the query runs on.</param>
    /// <returns>The groups by exact type identifier.</returns>
    internal static IQueryable<IGrouping<EventTypeGroupingKey, EventEntry>> GroupByExactEventType(this IQueryable<EventEntry> query, DbContext context) =>
        context.Database.IsSqlServer()
            ? query.GroupBy(e => new EventTypeGroupingKey { Id = EF.Functions.Collate(e.Type, BinaryCollation), Bytes = ByteLength(e.Type) })
            : query.GroupBy(e => new EventTypeGroupingKey { Id = e.Type, Bytes = 0 });

    /// <inheritdoc cref="ByteLength(EventSourceId)"/>
    /// <param name="value">The stored value.</param>
    internal static int ByteLength(EventTypeId value) => throw new NotSupportedException();

    static Expression<Func<EventTypeId, bool>> MatchesEventTypesOfLength(int bytes, List<EventTypeId> ids) =>
        id => ByteLength(id) == bytes && ids.Contains(EF.Functions.Collate(id, BinaryCollation));

    /// <summary>
    /// The grouping key for a sequence event type.
    /// </summary>
    internal sealed class EventTypeGroupingKey
    {
        /// <summary>
        /// Gets the event type identifier.
        /// </summary>
        public required EventTypeId Id { get; init; }

        /// <summary>
        /// Gets the length discriminator for SQL Server, where BIN2 still pads comparisons.
        /// </summary>
        public int Bytes { get; init; }
    }
}
