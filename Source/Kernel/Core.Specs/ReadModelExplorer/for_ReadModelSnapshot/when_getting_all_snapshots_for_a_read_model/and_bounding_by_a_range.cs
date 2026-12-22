// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModelExplorer.for_ReadModelSnapshot.when_getting_all_snapshots_for_a_read_model;

public class and_bounding_by_a_range : given.a_projection_with_a_history
{
    IEnumerable<ReadModelSnapshot> _page;

    async Task Because() => _page = await Snapshots(nameof(ReadModelSnapshotGrouping.Event), from: 2, to: 3);

    [Fact] void should_return_only_the_events_inside_the_inclusive_range() =>
        _page.SelectMany(snapshot => snapshot.Events).Select(@event => @event.Context.SequenceNumber).ShouldEqual<ulong>([2, 3]);

    [Fact] void should_not_offer_a_continuation() => _page.Last().ContinuationToken.ShouldBeNull();
}
