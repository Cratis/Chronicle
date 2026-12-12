// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Cratis.Arc.EntityFrameworkCore.Concepts;
using Cratis.Chronicle.Storage.EventSequences;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_OccurredHistogram;

public class when_translating_for_supported_providers : Specification
{
    Dictionary<HistogramResolution, string> _sqlite;
    Dictionary<HistogramResolution, string> _postgresql;
    Dictionary<HistogramResolution, string> _sqlServer;

    void Because()
    {
        _sqlite = Translate(options => options.UseSqlite("Data Source=:memory:"), OccurredHistogram.SqliteKeys);
        _postgresql = Translate(options => options.UseNpgsql("Host=localhost;Database=test;Username=test;Password=test"), OccurredHistogram.PostgreSqlStarts);
        _sqlServer = Translate(options => options.UseSqlServer("Server=localhost;Database=test;User Id=test;Password=test;TrustServerCertificate=true"), OccurredHistogram.SqlServerKeys);
    }

    [Fact]
    void should_group_in_the_database_for_every_provider_and_resolution()
    {
        foreach (var query in _sqlite.Values.Concat(_postgresql.Values).Concat(_sqlServer.Values))
        {
            query.ShouldContain("GROUP BY");
        }
    }

    [Fact]
    void should_use_date_trunc_in_utc_on_postgresql()
    {
        foreach (var query in _postgresql.Values)
        {
            query.ShouldContain("date_trunc(");
            query.ShouldContain("'UTC'");
        }
    }

    [Fact]
    void should_group_by_epoch_seconds_or_utc_calendar_month_on_sql_server()
    {
        foreach (var (resolution, query) in _sqlServer)
        {
            if (resolution == HistogramResolution.Month)
            {
                query.ShouldContain("AT TIME ZONE");
                query.ShouldContain("'UTC'");
            }
            else
            {
                query.ShouldContain("DATEDIFF_BIG");
            }

            query.Contains("weekday", StringComparison.OrdinalIgnoreCase).ShouldBeFalse();
            query.Contains("DATEFIRST", StringComparison.OrdinalIgnoreCase).ShouldBeFalse();
        }
    }

    [Fact]
    void should_normalize_the_stored_timestamp_on_sqlite()
    {
        foreach (var query in _sqlite.Values)
        {
            query.ShouldContain("strftime");
            query.ShouldContain("substr");
        }
    }

    static Dictionary<HistogramResolution, string> Translate<TKey>(
        Func<DbContextOptionsBuilder<EventSequenceDbContext>, DbContextOptionsBuilder<EventSequenceDbContext>> configure,
        Func<IQueryable<EventEntry>, HistogramResolution, IQueryable<TKey>> keys)
    {
        var builder = configure(new DbContextOptionsBuilder<EventSequenceDbContext>());
        var connection = RelationalOptionsExtension.Extract(builder.Options).ConnectionString!;
        var options = connection.GetDatabaseType() == DatabaseType.PostgreSql
            ? SpecDbContextOptions.Kernel<EventSequenceDbContext>(connection)
            : builder.AddConceptAsSupport().WithoutServiceProviderCaching().Options;
        using var context = new EventSequenceDbContext(options, "events", Substitute.For<IEventSequenceMigrator>());
        return Enum.GetValues<HistogramResolution>().ToDictionary(
            resolution => resolution,
            resolution => OccurredHistogram.Group(keys(context.Events, resolution)).ToQueryString());
    }
}
