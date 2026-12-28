// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.Projections;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections.for_ProjectionFuturesStorage;

public class when_listing_parked_futures_after_a_removal : given.a_storage_with_two_futures
{
    Dictionary<ProjectionFutureId, ParkedFutureScanEntry> _entries;
    IEnumerable<ParkedFutureScanEntry> _end;

    async Task Establish()
    {
        await _storage.StripAndPark(_future.ProjectionId, _second.Id, ParkReason.RetryFailedAfterAge, _parkedAt);
        await _storage.Park(_future.ProjectionId, _future.Id, ParkReason.RetryFailedAfterAge, _parkedAt);
    }

    async Task Because()
    {
        var earlier = (await _storage.GetParkedAfter(_future.ProjectionId, null, 1)).Single();
        await _storage.Remove(_future.ProjectionId, earlier.Id);
        var later = (await _storage.GetParkedAfter(_future.ProjectionId, earlier.Id, 1)).Single();
        _end = await _storage.GetParkedAfter(_future.ProjectionId, later.Id, 1);
        _entries = new[] { earlier, later }.ToDictionary(entry => entry.Id);
    }

    [Fact] void should_include_the_row_that_holds_content() =>
        (_entries[_future.Id].SequenceNumber, _entries[_future.Id].HoldsContent).ShouldEqual((_future.Event.Context.SequenceNumber, true));

    [Fact] void should_include_the_stripped_row() =>
        (_entries[_second.Id].SequenceNumber, _entries[_second.Id].HoldsContent).ShouldEqual((_second.Event.Context.SequenceNumber, false));

    [Fact] void should_stop_after_both_rows() => _end.ShouldBeEmpty();
}
