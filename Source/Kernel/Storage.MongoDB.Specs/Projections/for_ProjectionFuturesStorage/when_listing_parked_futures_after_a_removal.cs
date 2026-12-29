// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using Cratis.Chronicle.Storage.Projections;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionFuturesStorage;

[Collection(MongoDBCollection.Name)]
public class when_listing_parked_futures_after_a_removal(MongoDBFixture fixture) : given.a_storage_with_two_futures(fixture)
{
    Dictionary<ProjectionFutureId, ParkedFutureScanEntry> _entries;
    IEnumerable<ParkedFutureScanEntry> _end;

    async Task Establish()
    {
        await _storage.StripAndPark(_projectionId, _second.Id, ParkReason.RetryFailedAfterAge, _parkedAt);
        await _storage.Park(_projectionId, _first.Id, ParkReason.RetryFailedAfterAge, _parkedAt);
    }

    async Task Because()
    {
        var earlier = (await _storage.GetParkedAfter(_projectionId, null, 1)).Single();
        await _storage.Remove(_projectionId, earlier.Id);
        var later = (await _storage.GetParkedAfter(_projectionId, earlier.Id, 1)).Single();
        _end = await _storage.GetParkedAfter(_projectionId, later.Id, 1);
        _entries = new[] { earlier, later }.ToDictionary(entry => entry.Id);
    }

    [Fact] void should_include_the_future_that_holds_content() =>
        (_entries[_first.Id].SequenceNumber, _entries[_first.Id].HoldsContent).ShouldEqual((_first.Event.Context.SequenceNumber, true));

    [Fact] void should_include_the_stripped_future() =>
        (_entries[_second.Id].SequenceNumber, _entries[_second.Id].HoldsContent).ShouldEqual((_second.Event.Context.SequenceNumber, false));

    [Fact] void should_stop_after_both_futures() => _end.ShouldBeEmpty();
}
