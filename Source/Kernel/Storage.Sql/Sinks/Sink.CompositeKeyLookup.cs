// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Globalization;
using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

public partial class Sink
{
    const int CompositeKeyLoadAttempts = 3;

    /// <inheritdoc/>
    public async Task<CompositeKeyLookupResult> FindByCompositeKey(Key key)
    {
        var parts = (ExpandoObject)key.Value;
        var legacyId = GetIdString(key);
        var encoding = CompositeKeyEncoding.Encode(parts);
        var ambiguous = CompositeKeyEncoding.IsLegacyIdAmbiguous(parts);
        await using var scope = await OpenScope(_tableName);
        var context = scope.DbContext;
        var stampQueryable = CanQueryCompositeKeyStamp(context, encoding);
        var keyName = context.Columns.Single(_ => _.IsKey).Name;

        for (var attempt = 0; attempt < CompositeKeyLoadAttempts; attempt++)
        {
            var decision = await DecideCompositeKey(context, encoding, legacyId, ambiguous);
            if (decision.Outcome != CompositeKeyLookupOutcome.Found) return new(decision.Outcome, null);
            var entity = decision.ByStamp || stampQueryable
                ? await LoadRow(context, decision.IdToLoad!, encoding, decision.ByStamp)
                : await context.Entries.AsNoTracking().FirstOrDefaultAsync(BuildIdPredicate(context, decision.IdToLoad!));

            // The row can change after it was matched. The database may also compare ids ignoring case, so only a row
            // with exactly the decided id is the one that was matched.
            if (entity is not null && string.Equals(Convert.ToString(entity[keyName], CultureInfo.InvariantCulture), decision.IdToLoad, StringComparison.Ordinal))
            {
                // The row's key column holds the flattened or encoded id. The requested parts are the key that was
                // matched, so restore them as the key property instead of splitting the stored string.
                return CompositeKeyLookupResult.Found(Materialize(entity, rebuildCompositeKey: false, knownKey: parts));
            }

            // The matched row changed or is gone. Stamping follows the committed write, so the same key may just have
            // been written again without its stamp yet. Decide again from the start.
        }

        // Out of attempts. No instance is returned from here, but a row that is gone is still not found.
        var last = await DecideCompositeKey(context, encoding, legacyId, ambiguous);
        return last.Outcome is CompositeKeyLookupOutcome.NotFound or CompositeKeyLookupOutcome.KeyCollision
            ? new(last.Outcome, null)
            : CompositeKeyLookupResult.AmbiguousLegacyKey;
    }

    static bool CanQueryCompositeKeyStamp(ReadModelDbContext context, string encoding) =>
        encoding.Length <= 850 &&
        context.Columns.Any(_ => _.IsCompositeKey) &&
        ShadowColumns.For(context).Any(_ => _.Name == SqlCompositeKeyShadow.ColumnName);

    static async Task<(CompositeKeyLookupOutcome Outcome, string? IdToLoad, bool ByStamp)> DecideCompositeKey(
        ReadModelDbContext context,
        string encoding,
        string legacyId,
        bool ambiguous)
    {
        var sql = context.GetService<ISqlGenerationHelper>();
        var table = sql.DelimitIdentifier(context.TableName);
        var keyColumn = sql.DelimitIdentifier(context.Columns.Single(_ => _.IsKey).Name);
        var idAlias = sql.DelimitIdentifier(nameof(SqlCompositeKeyLookup.Candidate.Id));
        var stampAlias = sql.DelimitIdentifier(nameof(SqlCompositeKeyLookup.Candidate.Stamp));
        SqlCompositeKeyLookup.Candidate[] candidates;
#pragma warning disable EF1002 // Only delimited identifiers are interpolated. Values use SQL parameters.
        if (CanQueryCompositeKeyStamp(context, encoding))
        {
            var stamp = sql.DelimitIdentifier(SqlCompositeKeyShadow.ColumnName);
            candidates = await ShadowColumns.Access(context, SqlCompositeKeyShadow.ColumnName, () => context.Database.SqlQueryRaw<SqlCompositeKeyLookup.Candidate>(
                $"SELECT {keyColumn} AS {idAlias}, {stamp} AS {stampAlias} FROM {table} WHERE {stamp} = {{0}} OR {keyColumn} = {{1}}", encoding, legacyId).ToArrayAsync());
        }
        else
        {
            candidates = await context.Database.SqlQueryRaw<SqlCompositeKeyLookup.Candidate>(
                $"SELECT {keyColumn} AS {idAlias}, NULL AS {stampAlias} FROM {table} WHERE {keyColumn} = {{0}}", legacyId).ToArrayAsync();
        }

#pragma warning restore EF1002
        return SqlCompositeKeyLookup.Decide(candidates, encoding, legacyId, ambiguous);
    }

    static async Task<DynamicReadModelEntity?> LoadRow(ReadModelDbContext context, string id, string encoding, bool byStamp)
    {
        var helper = context.GetService<ISqlGenerationHelper>();
        var table = helper.DelimitIdentifier(context.TableName);
        var keyColumn = helper.DelimitIdentifier(context.Columns.Single(_ => _.IsKey).Name);
        var stamp = $"t.{helper.DelimitIdentifier(SqlCompositeKeyShadow.ColumnName)}";

        // Only the mapped columns: results are matched to properties by name ignoring case, so a leftover column that
        // differs only in case could otherwise be read in place of the mapped one.
        var columns = string.Join(", ", context.Model.FindEntityType(context.TableName)!.GetProperties().Select(_ => $"t.{helper.DelimitIdentifier(_.GetColumnName())}"));

        // SQL Server's default collation ignores case, which would accept the stamp of another key.
        var collation = context.Database.GetDatabaseType() == DatabaseType.SqlServer ? " COLLATE Latin1_General_100_BIN2" : string.Empty;

        // A row matched by its stamp must still carry it. A row matched by its legacy id must not carry another key's stamp.
        var condition = byStamp
            ? $"{stamp}{collation} = {{1}}"
            : $"({stamp} IS NULL OR {stamp}{collation} = {{1}} OR {stamp}{collation} NOT LIKE {{2}})";
        object[] values = byStamp ? [id, encoding] : [id, encoding, $"{CompositeKeyEncoding.Prefix}%"];

        // One statement, so the row that is returned is the row that satisfies the condition.
        var sql = $"SELECT {columns} FROM {table} t WHERE t.{keyColumn} = {{0}} AND {condition}";
#pragma warning disable EF1002 // Only delimited identifiers and a fixed collation are interpolated. Values use SQL parameters.
        var rows = await ShadowColumns.Access(context, SqlCompositeKeyShadow.ColumnName, () => context.Entries.FromSqlRaw(sql, values).AsNoTracking().ToListAsync());
#pragma warning restore EF1002
        return rows.SingleOrDefault();
    }
}
