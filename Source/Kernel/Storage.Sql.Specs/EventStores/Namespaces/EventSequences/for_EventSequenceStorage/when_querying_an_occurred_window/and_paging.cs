// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_querying_an_occurred_window;

public class and_paging : given.a_storage_with_events_at_different_offsets
{
    IEnumerable<ulong> _sequenceNumbers;

    async Task Because()
    {
        using var page = await _storage.GetPage(new() { OccurredFrom = _from, OccurredTo = _to }, 0, 10);
        await page.MoveNext();
        _sequenceNumbers = page.Current.Select(_ => _.Context.SequenceNumber.Value).ToArray();
    }

    [Fact] void should_return_events_inside_the_window_compared_as_instants() => _sequenceNumbers.ShouldEqual([1UL, 2UL, 5UL]);
}
