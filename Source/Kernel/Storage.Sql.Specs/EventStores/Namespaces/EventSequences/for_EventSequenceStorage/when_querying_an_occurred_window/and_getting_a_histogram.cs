// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_querying_an_occurred_window;

public class and_getting_a_histogram : given.a_storage_with_events_at_different_offsets
{
    IEnumerable<HistogramBucket> _buckets;

    async Task Because() => _buckets = await _storage.GetHistogram(HistogramResolution.Day, new() { OccurredFrom = _from, OccurredTo = _to });

    [Fact] void should_count_only_events_inside_the_window() => _buckets.Sum(_ => _.Count).ShouldEqual(3L);
}
