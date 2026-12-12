// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Cluster.for_ReminderTable;

public class when_translating_reminder_reads : Specification
{
    static readonly GrainId _grain = GrainId.Create("observer", "some-observer");

    [Theory]
    [InlineData(DatabaseType.Sqlite)]
    [InlineData(DatabaseType.PostgreSql)]
    [InlineData(DatabaseType.SqlServer)]
    async Task should_read_a_wrapping_range_as_two_branches(DatabaseType provider)
    {
        await using var context = CreateContext(provider);
        var sql = ReminderTable.InRange(context, 900, 100).ToQueryString();
        sql.ShouldContain("UNION ALL");
        sql.ShouldNotContain(" OR ");
    }

    [Theory]
    [InlineData(DatabaseType.Sqlite)]
    [InlineData(DatabaseType.PostgreSql)]
    [InlineData(DatabaseType.SqlServer)]
    async Task should_look_up_a_grain_by_its_hash_and_exact_id(DatabaseType provider)
    {
        await using var context = CreateContext(provider);
        var sql = ReminderTable.ForGrain(context, _grain).ToQueryString();
        var quote = provider == DatabaseType.SqlServer ? ']' : '"';
        sql.ShouldContain($"GrainHash{quote} =");
        sql.ShouldContain($"GrainId{quote} =");
        if (provider == DatabaseType.SqlServer)
        {
            sql.ShouldContain("Latin1_General_100_BIN2");
            sql.ShouldContain("DATALENGTH");
        }
    }

    static ClusterDbContext CreateContext(DatabaseType provider) => new(SpecDbContextOptions.Kernel<ClusterDbContext>(provider switch
    {
        DatabaseType.Sqlite => "Data Source=:memory:",
        DatabaseType.PostgreSql => "Host=localhost;Database=x",
        DatabaseType.SqlServer => "Server=.;Database=x",
        _ => throw new ArgumentOutOfRangeException(nameof(provider))
    }));
}
