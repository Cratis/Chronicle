// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_composite_key;

public class and_the_row_is_removed_between_the_reads : given.a_composite_key_lookup_table
{
    readonly given.BetweenTheReads _betweenTheReads = new(Table);

    protected override ISqlSinkHarness CreateHarness() => new SqlSinkHarness { Interceptors = [_betweenTheReads] };

    async Task Establish()
    {
        await Write("a", "b", "removed");
        _betweenTheReads.Arm(Remove);
    }

    async Task Because() => _result = await Lookup("a", "b");

    [Fact] void should_have_removed_the_row() => _betweenTheReads.Changed.ShouldBeTrue();
    [Fact] void should_not_find_the_instance() => _result.Outcome.ShouldEqual(CompositeKeyLookupOutcome.NotFound);

    async Task Remove()
    {
        await using var context = CreateContext();
        var command = $"DELETE FROM {context.GetService<ISqlGenerationHelper>().DelimitIdentifier(Table)}";
        await context.Database.ExecuteSqlAsync(FormattableStringFactory.Create(command));
    }
}
