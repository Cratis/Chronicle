// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModelExplorer.for_ReadModelSnapshot.when_getting_all_snapshots_for_a_read_model;

public class and_no_bounds_are_given : given.a_projection_with_a_history
{
    IEnumerable<ReadModelSnapshot> _snapshots;

    async Task Because() => _snapshots = await AllSnapshots(nameof(ReadModelSnapshotGrouping.Event));

    [Fact] async Task should_not_fetch_the_sequence_tail() => await _eventSequenceStorage.DidNotReceive().GetTailSequenceNumber();
    [Fact] void should_not_offer_a_continuation() => _snapshots.Select(snapshot => snapshot.ContinuationToken).All(token => token is null).ShouldBeTrue();
}
