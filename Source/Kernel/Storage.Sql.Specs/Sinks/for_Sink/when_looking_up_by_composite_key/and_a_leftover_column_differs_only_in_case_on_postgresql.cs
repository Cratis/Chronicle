// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_composite_key;

[Collection(PostgreSqlCollection.Name)]
public class and_a_leftover_column_differs_only_in_case_on_postgresql(PostgreSqlFixture fixture) : given.a_composite_key_lookup_table
{
    protected override ISqlSinkHarness CreateHarness() => new PostgreSqlSinkHarness { Fixture = fixture };

    async Task Establish()
    {
        await Write("a", "b", "initial");
        await using var context = CreateContext();

        // The leftover column has to come before the mapped one in the table to be picked up by name.
        await context.Database.ExecuteSqlRawAsync("ALTER TABLE composite_shadows RENAME COLUMN name TO \"Name\"");
        await context.Database.ExecuteSqlRawAsync("ALTER TABLE composite_shadows ADD COLUMN name text NULL");
        await context.Database.ExecuteSqlRawAsync("UPDATE composite_shadows SET name = 'current', \"Name\" = 'leftover'");
    }

    async Task Because() => _result = await Lookup("a", "b");

    [Fact] void should_find_the_instance() => _result.Outcome.ShouldEqual(CompositeKeyLookupOutcome.Found);
    [Fact] void should_read_the_mapped_column() => ((IDictionary<string, object?>)_result.Instance!)["name"].ShouldEqual("current");
}
