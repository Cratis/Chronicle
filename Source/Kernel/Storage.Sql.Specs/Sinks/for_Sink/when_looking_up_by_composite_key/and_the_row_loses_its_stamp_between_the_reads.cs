// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_composite_key;

public class and_the_row_loses_its_stamp_between_the_reads : given.a_composite_key_lookup_table
{
    readonly given.BetweenTheReads _betweenTheReads = new(Table);

    protected override ISqlSinkHarness CreateHarness() => new SqlSinkHarness { Interceptors = [_betweenTheReads] };

    async Task Establish()
    {
        await Write("a", "b", "rewritten");

        // The state of a row that is written again and not stamped yet.
        _betweenTheReads.Arm(() => SetStamp(null));
    }

    async Task Because() => _result = await Lookup("a", "b");

    [Fact] void should_have_removed_the_stamp() => _betweenTheReads.Changed.ShouldBeTrue();
    [Fact] void should_find_the_instance() => _result.Outcome.ShouldEqual(CompositeKeyLookupOutcome.Found);
    [Fact] void should_return_the_instance() => ((IDictionary<string, object?>)_result.Instance!)["name"].ShouldEqual("rewritten");
}
