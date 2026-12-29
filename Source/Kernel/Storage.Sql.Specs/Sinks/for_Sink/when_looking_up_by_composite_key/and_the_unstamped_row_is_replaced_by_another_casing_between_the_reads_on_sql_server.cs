// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_composite_key;

[Collection(SqlServerCollection.Name)]
public class and_the_unstamped_row_is_replaced_by_another_casing_between_the_reads_on_sql_server(SqlServerFixture fixture) : given.a_composite_key_lookup_table
{
    readonly given.BetweenTheReads _betweenTheReads = new(Table);

    protected override ISqlSinkHarness CreateHarness() => new SqlServerSinkHarness { Fixture = fixture, Interceptors = [_betweenTheReads] };

    async Task Establish()
    {
        await Write("a", "b", "decided");
        await SetStamp(null);
        _betweenTheReads.Arm(Replace);
    }

    async Task Because() => _result = await Lookup("a", "b");

    [Fact] void should_have_replaced_the_row() => _betweenTheReads.Changed.ShouldBeTrue();
    [Fact] void should_not_find_the_instance() => _result.Outcome.ShouldEqual(CompositeKeyLookupOutcome.NotFound);
    [Fact] void should_not_return_the_replacement() => _result.Instance.ShouldBeNull();

    async Task Replace()
    {
        await using var context = CreateContext();
        var command = $"DELETE FROM {context.GetService<ISqlGenerationHelper>().DelimitIdentifier(Table)}";
        await context.Database.ExecuteSqlAsync(FormattableStringFactory.Create(command));
        await Write("a", "B", "replacement");
        await SetStamp(null);
    }
}
