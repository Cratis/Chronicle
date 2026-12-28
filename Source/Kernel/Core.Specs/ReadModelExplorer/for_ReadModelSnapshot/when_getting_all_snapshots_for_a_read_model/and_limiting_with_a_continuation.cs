// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModelExplorer.for_ReadModelSnapshot.when_getting_all_snapshots_for_a_read_model;

public class and_limiting_with_a_continuation : given.a_projection_with_a_history
{
    IEnumerable<ReadModelSnapshot> _unbounded;
    IEnumerable<ReadModelSnapshot> _firstPage;
    IEnumerable<ReadModelSnapshot> _secondPage;

    async Task Establish()
    {
        _unbounded = await AllSnapshots(nameof(ReadModelSnapshotGrouping.Event));
        _firstPage = await Snapshots(nameof(ReadModelSnapshotGrouping.Event), limit: 2);
    }

    async Task Because() => _secondPage = await Snapshots(nameof(ReadModelSnapshotGrouping.Event), limit: 2, token: _firstPage.Last().ContinuationToken);

    [Fact] void should_return_two_snapshots_on_the_first_page() => _firstPage.Count().ShouldEqual(2);
    [Fact] void should_keep_the_first_snapshot_free_of_a_continuation() => _firstPage.First().ContinuationToken.ShouldBeNull();
    [Fact] void should_return_all_snapshots_across_both_pages_without_duplicates() =>
        SequenceNumbers(_firstPage.Concat(_secondPage)).ShouldEqual(SequenceNumbers(_unbounded));

    [Fact] void should_not_offer_a_continuation_after_the_second_page() => _secondPage.Last().ContinuationToken.ShouldBeNull();

    static IEnumerable<ulong> SequenceNumbers(IEnumerable<ReadModelSnapshot> snapshots) =>
        snapshots.Select(snapshot => snapshot.Events.Single().Context.SequenceNumber);
}
