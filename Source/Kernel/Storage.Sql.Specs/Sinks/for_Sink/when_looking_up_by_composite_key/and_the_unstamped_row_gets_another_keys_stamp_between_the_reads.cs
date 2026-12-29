// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_composite_key;

public class and_the_unstamped_row_gets_another_keys_stamp_between_the_reads : given.a_composite_key_lookup_table
{
    readonly given.BetweenTheReads _betweenTheReads = new(Table);

    protected override ISqlSinkHarness CreateHarness() => new SqlSinkHarness { Interceptors = [_betweenTheReads] };

    async Task Establish()
    {
        await Write("a", "b", "other");
        await SetStamp(null);
        _betweenTheReads.Arm(() => SetStamp($"{CompositeKeyEncoding.Prefix}another"));
    }

    async Task Because() => _result = await Lookup("a", "b");

    [Fact] void should_have_changed_the_stamp() => _betweenTheReads.Changed.ShouldBeTrue();
    [Fact] void should_report_a_collision() => _result.Outcome.ShouldEqual(CompositeKeyLookupOutcome.KeyCollision);
    [Fact] void should_not_return_an_instance() => _result.Instance.ShouldBeNull();
}
