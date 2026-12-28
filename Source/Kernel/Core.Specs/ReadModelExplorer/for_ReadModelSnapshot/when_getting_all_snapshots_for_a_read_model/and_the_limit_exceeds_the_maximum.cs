// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModelExplorer.for_ReadModelSnapshot.when_getting_all_snapshots_for_a_read_model;

public class and_the_limit_exceeds_the_maximum : given.a_projection_with_a_history
{
    IEnumerable<ReadModelSnapshot> _page;

    protected override int MaxSnapshotsPerPage => 2;

    async Task Because() => _page = await Snapshots(nameof(ReadModelSnapshotGrouping.Event), limit: 50);

    [Fact] void should_cap_the_page_at_the_maximum() => _page.Count().ShouldEqual(2);
    [Fact] void should_offer_a_continuation() => _page.Last().ContinuationToken.ShouldNotBeNull();
}
