// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_querying_an_occurred_window;

public class and_sorting_by_occurred : given.a_storage_with_events_at_different_offsets
{
    IEnumerable<ulong> _sequenceNumbers;

    async Task Because()
    {
        using var page = await _storage.GetPage(new(), 0, 10, new(EventSequenceQuerySortBy.Occurred, Descending: true));
        await page.MoveNext();
        _sequenceNumbers = page.Current.Select(_ => _.Context.SequenceNumber.Value).ToArray();
    }

    [Fact] void should_order_by_instant_regardless_of_offset() => _sequenceNumbers.ShouldEqual([3UL, 4UL, 2UL, 1UL, 5UL, 0UL]);
}
