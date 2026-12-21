// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_measuring_the_bulk_state_cache;

public class and_a_failed_partition_is_evicted : given.a_metered_bulk_sink
{
    async Task Establish()
    {
        _throwFirstBatch = true;
        await _sink.BeginBulk();
        await Apply(_firstKey, 1, 1UL);
    }

    async Task Because()
    {
        await _sink.FlushBulk();
        ObserveCacheUsage();
    }

    [Fact] void should_subtract_the_evicted_entry() => _entries.ShouldEqual(0d);
    [Fact] void should_subtract_the_evicted_size() => _estimatedBytes.ShouldEqual(0d);
}
