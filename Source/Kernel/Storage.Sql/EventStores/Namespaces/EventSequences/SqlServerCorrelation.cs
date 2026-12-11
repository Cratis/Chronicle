// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data;
using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;

/// <summary>
/// Narrows event queries by correlation ID through the indexable key of the SQL Server event sequence table.
/// </summary>
/// <remarks>
/// The correlation ID is stored as NVARCHAR(MAX), which SQL Server cannot use as an index key. The table therefore gets a
/// non-persisted computed column that casts it to NVARCHAR(64). The query repeats the same cast, which SQL Server matches
/// to the index on that column, with the search value cast by the server in the same way (so both sides truncate identically), followed by the exact comparison on the stored value. The query never names the computed
/// column, so it works before the column exists and EF never writes it.
/// </remarks>
internal static class SqlServerCorrelation
{
    /// <summary>
    /// The name of the computed column holding the indexable key.
    /// </summary>
    internal const string KeyColumn = "CorrelationIdKey";

    /// <summary>
    /// The length of the indexable key.
    /// </summary>
    internal const int KeyLength = 64;

    /// <summary>
    /// Narrow a query to the events of a correlation.
    /// </summary>
    /// <param name="query">The query to narrow.</param>
    /// <param name="context">The context the query runs on.</param>
    /// <param name="correlationId">The serialized correlation ID to match.</param>
    /// <returns>The narrowed query.</returns>
    internal static IQueryable<EventEntry> WhereCorrelation(this IQueryable<EventEntry> query, DbContext context, string correlationId)
    {
        if (!context.Database.IsSqlServer())
        {
            return query.Where(e => e.CorrelationId == correlationId);
        }

        // Truncation of a surrogate pair can differ between the collations of the column and the parameter, so those values use the exact comparison alone.
        if (correlationId.Any(char.IsSurrogate))
        {
            return query.Where(e => e.CorrelationId == correlationId);
        }

        return query.Where(e => Key(e.CorrelationId) == Key(correlationId) && e.CorrelationId == correlationId);
    }

    /// <summary>
    /// Gets the indexable key of a stored value. Only valid inside a query on SQL Server, where it is the cast the computed column uses.
    /// </summary>
    /// <param name="value">The stored value.</param>
    /// <returns>The value cast to NVARCHAR(<see cref="KeyLength"/>).</returns>
    /// <exception cref="NotSupportedException">Always thrown when called outside a query.</exception>
    internal static string Key(string value) => throw new NotSupportedException();

    /// <summary>
    /// Registers the server side key function.
    /// </summary>
    /// <param name="modelBuilder">The <see cref="ModelBuilder"/> to register on.</param>
    internal static void Register(ModelBuilder modelBuilder)
    {
        var mapping = new StringTypeMapping($"nvarchar({KeyLength})", DbType.String, unicode: true, size: KeyLength);
        modelBuilder
            .HasDbFunction(typeof(SqlServerCorrelation).GetMethod(nameof(Key), BindingFlags.Static | BindingFlags.NonPublic)!)
            .HasTranslation(args => new SqlUnaryExpression(ExpressionType.Convert, args[0], typeof(string), mapping));
    }
}
