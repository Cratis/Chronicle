// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Linq.Expressions;
using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using static Cratis.Chronicle.Storage.Sql.Sinks.JsonColumnCoercion;
using static Cratis.Chronicle.Storage.Sql.Sinks.JsonColumnDocuments;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

public partial class Sink
{
    static bool UsesDecimalSortKey(ReadModelDbContext context, ProjectedColumn column) =>
        context.Database.IsSqlite() && SqliteDecimalSortKey.IsDecimal(column);

    static Task<List<DynamicReadModelEntity>> DecimalCandidates(ReadModelDbContext context, ProjectedColumn column, decimal value, bool tracking)
    {
        var shadow = SqliteDecimalSortKey.ColumnNameFor(column.Name);
        var helper = context.GetService<ISqlGenerationHelper>();
        var sql = $"SELECT t.* FROM {helper.DelimitIdentifier(context.TableName)} t WHERE t.{helper.DelimitIdentifier(shadow)} = {{0}}";
        return ShadowColumns.Access(context, shadow, () =>
        {
#pragma warning disable EF1002 // All identifiers are provider-delimited and the sort key is parameterized.
            var query = context.Entries.FromSqlRaw(sql, SqliteDecimalSortKey.For(value));
#pragma warning restore EF1002
            return (tracking ? query : query.AsNoTracking()).ToListAsync();
        });
    }

    static IQueryable<DynamicReadModelEntity> JsonCandidates(ReadModelDbContext context, (string Sql, object[] Parameters)? candidate)
    {
#pragma warning disable EF1002 // All identifiers are delimited; values remain SQL parameters.
        return candidate is { } query ? context.Entries.FromSqlRaw(query.Sql, query.Parameters) : context.Entries;
#pragma warning restore EF1002
    }

    static (string Sql, object[] Parameters)? ScalarPathCandidateQuery(
        DatabaseType databaseType,
        (string Table, string Json, string Key) columns,
        IReadOnlyList<string> path,
        (string Value, string Unwrapped) text,
        long? integral)
    {
        var sql = JsonCandidateSql.CreateScalarPath(databaseType, columns.Table, columns.Json, columns.Key, path.Count, integral is not null ? path.Count + 2 : null);
        if (sql is null) return null;
        object[] parameters = integral is { } number
            ? [text.Value, text.Unwrapped, .. path, number]
            : [text.Value, text.Unwrapped, .. path];
        return (sql, parameters);
    }

    static bool IsSimplePathSegment(string segment) => segment.Length > 0 && segment.All(character => char.IsAsciiLetterOrDigit(character) || character == '_');

    static long? IntegralCandidate(object value, string valueText, string unwrappedText)
    {
        // A custom negative sign can give two distinct integers the same text representation.
        if (valueText != unwrappedText || NumberFormatInfo.CurrentInfo.NegativeSign != "-") return null;
        return value switch
        {
            sbyte or byte or short or ushort or int or uint or long => Convert.ToInt64(value, CultureInfo.InvariantCulture),
            ulong number when number <= long.MaxValue => (long)number,
            _ => null
        };
    }

    async Task<List<DynamicReadModelEntity>> CandidateEntries(
        ReadModelDbContext context,
        ProjectedColumn column,
        object? value,
        IReadOnlyList<string>? identityPath,
        bool tracking = true)
    {
        if (UsesDecimalSortKey(context, column) && UnwrapConceptValue(value) is decimal number)
        {
            return await DecimalCandidates(context, column, number, tracking);
        }
        IQueryable<DynamicReadModelEntity> query = context.Entries;
        if (value is not null)
        {
            query = column.IsJson
                ? JsonCandidates(context, JsonCandidateQuery(context, column, value, identityPath))
                : ScalarCandidates(query, context.Database.GetDatabaseType(), column, value);
        }
        if (!tracking) query = query.AsNoTracking();
        return await query.ToListAsync();
    }

    async Task<List<CandidateDocument>> CandidateDocuments(
        ReadModelDbContext context,
        ProjectedColumn column,
        ProjectedColumn keyColumn,
        object? value,
        IReadOnlyList<string>? identityPath)
    {
        var candidate = value is null ? null : JsonCandidateQuery(context, column, value, identityPath);
        var query = JsonCandidates(context, candidate).AsNoTracking();
        if (candidate is not null && context.Database.GetDatabaseType() == DatabaseType.SqlServer)
        {
            // SQL Server's top-level CTE cannot be composed as a projection in EF.
            var entries = await query.ToListAsync();
            return [.. entries.Select(entry => new CandidateDocument(entry[keyColumn.Name], entry[column.Name] as string))];
        }

        var entry = Expression.Parameter(typeof(DynamicReadModelEntity), "entry");
        var key = Expression.Call(typeof(EF), nameof(EF.Property), [keyColumn.ClrType], entry, Expression.Constant(keyColumn.Name));
        var json = Expression.Call(typeof(EF), nameof(EF.Property), [typeof(string)], entry, Expression.Constant(column.Name));
        var constructor = typeof(CandidateDocument).GetConstructors().Single();
        var document = Expression.New(constructor, Expression.Convert(key, typeof(object)), json);
        return await query.Select(Expression.Lambda<Func<DynamicReadModelEntity, CandidateDocument>>(document, entry)).ToListAsync();
    }

    (string Sql, object[] Parameters)? JsonCandidateQuery(
        ReadModelDbContext context,
        ProjectedColumn column,
        object value,
        IReadOnlyList<string>? identityPath)
    {
        var unwrapped = UnwrapConceptValue(value);
        var composite = StructuralKeyEquality.IsStructured(unwrapped);
        var candidate = composite ? CompositeKeyCandidate.StringLeaf(unwrapped) : unwrapped;

        // Keep broad handling when no safe scalar representation is available.
        if (ChildKeyComparison.RequiresJsonScan(candidate)) return null;
        var key = _columns.FirstOrDefault(column => column.IsKey);
        if (key is null) return null;
        var helper = context.GetService<ISqlGenerationHelper>();
        var columns = (
            Table: helper.DelimitIdentifier(context.TableName),
            Json: helper.DelimitIdentifier(column.Name),
            Key: helper.DelimitIdentifier(key.Name));
        var databaseType = context.Database.GetDatabaseType();
        var text = (Value: (composite ? candidate : value).ToString() ?? string.Empty, Unwrapped: candidate.ToString() ?? string.Empty);
        if (!composite && identityPath is { Count: > 0 } && identityPath.All(IsSimplePathSegment) &&
            ScalarPathCandidateQuery(databaseType, columns, identityPath, text, IntegralCandidate(candidate, text.Value, text.Unwrapped)) is { } pathQuery)
        {
            return pathQuery;
        }

        // The coarse fallback admits numeric/boolean representations for scalar searches.
        // Composite searches still constrain only a string leaf; exact matching remains in memory.
        var sql = JsonCandidateSql.Create(databaseType, columns.Table, columns.Json, columns.Key, composite);
        return sql is null ? null : (sql, [text.Value, text.Unwrapped]);
    }

    IQueryable<DynamicReadModelEntity> ScalarCandidates(IQueryable<DynamicReadModelEntity> query, DatabaseType databaseType, ProjectedColumn column, object value)
    {
        var unwrapped = UnwrapConceptValue(value);
        if (unwrapped is null) return query;
        var type = Nullable.GetUnderlyingType(column.ClrType) ?? column.ClrType;

        // Loose comparison can match temporal ToString values with differing fractional
        // seconds. Other numeric representations of a SQLite decimal also remain advisory;
        // only an actual decimal (including an unwrapped concept) uses exact canonical narrowing.
        if (type == typeof(DateTime) || type == typeof(DateTimeOffset) || type == typeof(TimeOnly) ||
            type == typeof(TimeSpan) || (type == typeof(decimal) && databaseType == DatabaseType.Sqlite))
        {
            return query;
        }
        if (type != typeof(string) && type != unwrapped.GetType()) return query;
        if ((unwrapped is double number && !double.IsFinite(number)) || (unwrapped is float single && !float.IsFinite(single))) return query;
        object? coerced;
        try
        {
            coerced = type == typeof(string) ? unwrapped.ToString() : CoerceForColumn(column, unwrapped);
        }
        catch (Exception exception) when (exception is FormatException or InvalidCastException or OverflowException or ArgumentException)
        {
            return query;
        }
        if (coerced is null || !type.IsInstanceOfType(coerced)) return query;
        var entry = Expression.Parameter(typeof(DynamicReadModelEntity), "entry");
        var property = Expression.Call(typeof(EF), nameof(EF.Property), [column.ClrType], entry, Expression.Constant(column.Name));
        var constant = Expression.Convert(Expression.Constant(coerced), column.ClrType);
        Expression predicate = Expression.Equal(property, constant);
        if (type == typeof(string))
        {
            predicate = Expression.OrElse(predicate, Expression.Equal(property, Expression.Constant(value.ToString(), typeof(string))));
            predicate = Expression.OrElse(predicate, Expression.Equal(property, Expression.Constant(unwrapped.ToString(), typeof(string))));
        }
        return query.Where(Expression.Lambda<Func<DynamicReadModelEntity, bool>>(predicate, entry));
    }
}
