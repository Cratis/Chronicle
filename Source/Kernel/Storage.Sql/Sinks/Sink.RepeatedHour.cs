// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

public partial class Sink
{
    int _reportedUnknownTimeZone;

    /// <summary>
    /// Get the time zone of a PostgreSQL session.
    /// </summary>
    /// <param name="context">The context using the session.</param>
    /// <returns>The time zone, or null when it cannot be resolved, which is logged once.</returns>
    TimeZoneInfo? SessionTimeZone(ReadModelDbContext context)
    {
        // Npgsql keeps the session's time zone up to date from what the server reports, so no query is needed.
        context.Database.OpenConnection();
        string name;
        try
        {
            name = ((NpgsqlConnection)context.Database.GetDbConnection()).PostgresParameters["TimeZone"];
        }
        finally
        {
            context.Database.CloseConnection();
        }

        if (TimeZoneInfo.TryFindSystemTimeZoneById(name, out var zone))
        {
            return zone;
        }

        if (Interlocked.Exchange(ref _reportedUnknownTimeZone, 1) == 0)
        {
            _logger.UnknownSessionTimeZone(_readModelIdentifier.Value, name);
        }

        return null;
    }

    /// <summary>
    /// PostgreSQL stores a date and time key as the local time of the session, so refuse a key whose local time occurs twice.
    /// </summary>
    /// <param name="context">The context the key is used on.</param>
    /// <param name="key">The key, as it is given to the database.</param>
    /// <returns>False when the time zone of the session cannot be resolved, so the key cannot be checked.</returns>
    /// <exception cref="DateTimeKeyInRepeatedHour">The key falls in a repeated hour.</exception>
    bool CheckRepeatedHour(ReadModelDbContext context, DateTime key)
    {
        if (context.Database.GetDatabaseType() != DatabaseType.PostgreSql)
        {
            return true;
        }

        if (SessionTimeZone(context) is not { } zone)
        {
            return false;
        }

        if (zone.IsAmbiguousTime(TimeZoneInfo.ConvertTimeFromUtc(key, zone)))
        {
            throw new DateTimeKeyInRepeatedHour(_readModelIdentifier, zone.Id);
        }

        return true;
    }

    /// <summary>
    /// Refuse a key before a write that sends other statements first, such as a claim or the joins of the same cycle.
    /// </summary>
    /// <param name="context">The context the key is used on.</param>
    /// <param name="id">The text of the key.</param>
    void EnsureKeyCanBeUsed(ReadModelDbContext context, string id) => _ = BuildIdPredicate(context, id);
}
