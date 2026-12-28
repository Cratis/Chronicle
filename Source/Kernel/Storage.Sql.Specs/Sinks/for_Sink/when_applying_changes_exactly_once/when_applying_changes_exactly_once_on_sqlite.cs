// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_applying_changes_exactly_once;

public class when_applying_changes_exactly_once_on_sqlite : when_applying_changes_exactly_once<SqlSinkHarness>
{
    [Fact]
    public async Task should_keep_long_partitions_with_a_shared_prefix_independent()
    {
        var prefix = new string('x', 450);
        await Deliver(_sink, $"{prefix}A", "counter", 20, Set(("x", 1)));

        var result = await Deliver(_sink, $"{prefix}B", "counter", 10, Set(("x", 2)));

        result.IsSuperseded.ShouldBeFalse();
        (await Value("counter")).ShouldEqual(2);
    }

    protected override SqlSinkHarness CreateHarness(SqlCommandCapture capture) => new() { Interceptors = [capture] };
}
