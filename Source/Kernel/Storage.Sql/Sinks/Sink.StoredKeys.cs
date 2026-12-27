// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <content>
/// PostgreSQL can read a date and time key back as local time, while a key is sent as an instant.
/// A row that is written back, or whose key is used again, therefore needs the key as it is sent.
/// </content>
public partial class Sink
{
    bool ReadsKeyAsLocalTime(ReadModelDbContext context) =>
        context.Database.GetDatabaseType() == DatabaseType.PostgreSql &&
        _columns.FirstOrDefault(column => column.IsKey) is { } keyColumn &&
        (Nullable.GetUnderlyingType(keyColumn.ClrType) ?? keyColumn.ClrType) == typeof(DateTime);

    async Task<DynamicReadModelEntity?> FindForWrite(ReadModelDbContext context, string id)
    {
        var (predicate, value) = LookupById(context, id);
        if (value is not DateTime || !ReadsKeyAsLocalTime(context))
        {
            return await context.Entries.FirstOrDefaultAsync(predicate);
        }

        var entity = await context.Entries.AsNoTracking().FirstOrDefaultAsync(predicate);
        return entity is null ? null : TrackWithKey(context, entity, value);
    }

    /// <summary>
    /// Track rows that were read untracked, refusing all of them before any is changed.
    /// </summary>
    /// <param name="context">The context that will write the rows.</param>
    /// <param name="rows">The rows to write.</param>
    /// <param name="zone">The time zone of the session.</param>
    /// <returns>The tracked rows.</returns>
    /// <exception cref="DateTimeKeyInRepeatedHour">The key of a row falls in a repeated hour.</exception>
    /// <exception cref="DateTimeKeyNotInTimeZone">The stored key does not exist in the session time zone.</exception>
    List<DynamicReadModelEntity> TrackByStoredKey(ReadModelDbContext context, IEnumerable<DynamicReadModelEntity> rows, TimeZoneInfo zone)
    {
        var name = _columns.First(column => column.IsKey).Name;
        var keyed = rows.Select(row =>
        {
            var key = (DateTime)row[name]!;
            if (key.Kind == DateTimeKind.Utc)
            {
                return (Row: row, Key: key);
            }

            if (zone.IsAmbiguousTime(key))
            {
                throw new DateTimeKeyInRepeatedHour(_readModelIdentifier, zone.Id);
            }

            return (Row: row, Key: StoredLocalKeyToUtc(key, zone));
        }).ToArray();

        return [.. keyed.Select(entry => TrackWithKey(context, entry.Row, entry.Key))];
    }

    DynamicReadModelEntity TrackWithKey(ReadModelDbContext context, DynamicReadModelEntity row, object key)
    {
        // Attaching keeps every value read as the original value. A row this context already tracks is used as it is,
        // which is what a tracked read would have given.
        var name = _columns.First(column => column.IsKey).Name;
        if (context.ChangeTracker.Entries<DynamicReadModelEntity>().FirstOrDefault(entry => Equals(entry.Entity[name], key)) is { } tracked)
        {
            return tracked.Entity;
        }

        row[name] = key;
        context.Entries.Attach(row);
        return row;
    }

    object KeyFromStored(ReadModelDbContext context, object stored) =>
        stored is DateTime { Kind: DateTimeKind.Unspecified } local && ReadsKeyAsLocalTime(context) && SessionTimeZone(context) is { } zone
            ? StoredLocalKeyToUtc(local, zone)
            : stored;

    DateTime StoredLocalKeyToUtc(DateTime local, TimeZoneInfo zone)
    {
        if (zone.IsInvalidTime(local))
        {
            throw new DateTimeKeyNotInTimeZone(_readModelIdentifier, zone.Id);
        }

        return TimeZoneInfo.ConvertTimeToUtc(local, zone);
    }
}
