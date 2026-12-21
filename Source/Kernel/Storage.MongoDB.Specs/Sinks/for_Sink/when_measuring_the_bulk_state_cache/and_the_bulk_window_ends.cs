// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_measuring_the_bulk_state_cache;

public class and_the_bulk_window_ends : given.a_metered_bulk_sink
{
    async Task Establish()
    {
        await _sink.BeginBulk();
        await Apply(_firstKey, 1, 1UL);
    }

    async Task Because()
    {
        await _sink.EndBulk();
        ObserveCacheUsage();
    }

    [Fact] void should_reset_the_entry_count() => _entries.ShouldEqual(0d);
    [Fact] void should_reset_the_estimated_size() => _estimatedBytes.ShouldEqual(0d);
}
