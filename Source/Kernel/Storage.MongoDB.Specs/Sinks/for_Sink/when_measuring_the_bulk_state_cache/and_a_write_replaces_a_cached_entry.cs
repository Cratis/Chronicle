// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_measuring_the_bulk_state_cache;

public class and_a_write_replaces_a_cached_entry : given.a_metered_bulk_sink
{
    double _originalSize;

    async Task Establish()
    {
        await _sink.BeginBulk();
        var changes = Changes(1);
        ((IDictionary<string, object?>)changes.CurrentState)["description"] = new string('a', 1024);
        await _sink.ApplyChanges(_firstKey, changes, 1UL);
        ObserveCacheUsage();
        _originalSize = _estimatedBytes;
    }

    async Task Because()
    {
        await Apply(_firstKey, 2, 2UL);
        ObserveCacheUsage();
    }

    [Fact] void should_still_count_one_entry() => _entries.ShouldEqual(1d);
    [Fact] void should_report_the_smaller_replacement_size() => (_estimatedBytes > 0 && _estimatedBytes < _originalSize).ShouldBeTrue();
}
