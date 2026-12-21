// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_measuring_the_bulk_state_cache;

public class and_a_write_is_admitted : given.a_metered_bulk_sink
{
    Task Establish() => _sink.BeginBulk();

    async Task Because()
    {
        await Apply(_firstKey, 1, 1UL);
        ObserveCacheUsage();
    }

    [Fact] void should_count_the_cached_entry() => _entries.ShouldEqual(1d);
    [Fact] void should_estimate_its_retained_size() => (_estimatedBytes > 0).ShouldBeTrue();
}
