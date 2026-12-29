// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <content>
/// PostgreSQL reads a legacy date and time key back as local time. A row that is written back, or whose key
/// is used again, needs the key as it is sent: an instant.
/// </content>
public partial class Sink
{
    /// <summary>
    /// Npgsql reads both PostgreSQL infinity values as unspecified, even from timestamptz columns.
    /// </summary>
    /// <param name="key">The key as it was read.</param>
    /// <returns>The key, as UTC when it is infinite.</returns>
    static DateTime NormalizeInfiniteKey(DateTime key) =>
        key == DateTime.MinValue || key == DateTime.MaxValue ? DateTime.SpecifyKind(key, DateTimeKind.Utc) : key;

    bool HasPostgreSqlDateTimeKey(ReadModelDbContext context) =>
        context.Database.GetDatabaseType() == DatabaseType.PostgreSql &&
        _columns.FirstOrDefault(column => column.IsKey) is { } keyColumn &&
        (Nullable.GetUnderlyingType(keyColumn.ClrType) ?? keyColumn.ClrType) == typeof(DateTime);

    async Task<DynamicReadModelEntity?> FindForWrite(ReadModelDbContext context, string id)
    {
        var (predicate, value) = LookupById(context, id);
        if (value is not DateTime || !HasPostgreSqlDateTimeKey(context))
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
    /// <returns>The tracked rows.</returns>
    /// <exception cref="DateTimeKeyInRepeatedHour">The key of a row falls in a repeated hour.</exception>
    /// <exception cref="DateTimeKeyNotInTimeZone">The stored key does not exist in the session time zone.</exception>
    /// <exception cref="DateTimeKeyInUnknownTimeZone">The session time zone of a legacy key cannot be resolved.</exception>
    List<DynamicReadModelEntity> TrackByStoredKey(ReadModelDbContext context, IEnumerable<DynamicReadModelEntity> rows)
    {
        var name = _columns.First(column => column.IsKey).Name;
        var keyed = new List<(DynamicReadModelEntity Row, DateTime Key)>();
        TimeZoneInfo? zone = null;
        foreach (var row in rows)
        {
            var key = NormalizeInfiniteKey((DateTime)row[name]!);
            if (key.Kind == DateTimeKind.Unspecified)
            {
                zone ??= RequireSessionTimeZone(context);
                if (zone.IsAmbiguousTime(key))
                {
                    throw new DateTimeKeyInRepeatedHour(_readModelIdentifier, zone.Id);
                }

                key = StoredLocalKeyToUtc(key, zone);
            }

            keyed.Add((row, key));
        }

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

    object KeyFromStored(ReadModelDbContext context, object stored)
    {
        if (stored is not DateTime { Kind: DateTimeKind.Unspecified } local || !HasPostgreSqlDateTimeKey(context))
        {
            return stored;
        }

        var key = NormalizeInfiniteKey(local);
        return key.Kind == DateTimeKind.Utc ? key : StoredLocalKeyToUtc(key, RequireSessionTimeZone(context));
    }

    TimeZoneInfo RequireSessionTimeZone(ReadModelDbContext context)
    {
        var name = SessionTimeZoneName(context);
        return TimeZoneInfo.TryFindSystemTimeZoneById(name, out var zone)
            ? zone
            : throw new DateTimeKeyInUnknownTimeZone(_readModelIdentifier, name);
    }

    DateTime StoredLocalKeyToUtc(DateTime local, TimeZoneInfo zone)
    {
        if (zone.IsInvalidTime(local))
        {
            throw new DateTimeKeyNotInTimeZone(_readModelIdentifier, zone.Id);
        }

        return TimeZoneInfo.ConvertTimeToUtc(local, zone);
    }
}
