// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_composite_key;

public class and_another_key_replaces_the_row_between_the_reads : given.a_composite_key_lookup_table_with_a_time
{
    readonly given.BetweenTheReads _betweenTheReads = new(Table);

    protected override ISqlSinkHarness CreateHarness() => new SqlSinkHarness { Interceptors = [_betweenTheReads] };

    async Task Establish()
    {
        await Write(_halfMinute, "stamped");
        _betweenTheReads.Arm(Replace);
    }

    async Task Because() => _result = await Lookup(_halfMinute);

    [Fact] void should_have_replaced_the_row() => _betweenTheReads.Changed.ShouldBeTrue();
    [Fact] void should_report_a_collision() => _result.Outcome.ShouldEqual(CompositeKeyLookupOutcome.KeyCollision);
    [Fact] void should_not_return_the_replacement() => _result.Instance.ShouldBeNull();

    async Task Replace()
    {
        await using var context = CreateContext();
        var command = $"DELETE FROM {context.GetService<ISqlGenerationHelper>().DelimitIdentifier(Table)}";
        await context.Database.ExecuteSqlAsync(FormattableStringFactory.Create(command));
        await Write(_wholeMinute, "replacement");
    }
}
