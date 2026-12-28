// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Chronicle.ReadModelExplorer.for_ReadModelSnapshot.when_getting_all_snapshots_for_a_read_model;

public class and_starting_mid_history : given.a_projection_with_a_history
{
    IEnumerable<ReadModelSnapshot> _page;

    async Task Because() => _page = await Snapshots(nameof(ReadModelSnapshotGrouping.Event), from: 3);

    [Fact] void should_keep_the_state_of_the_events_before_the_range() => JsonElement.Parse(_page.First().Instance).GetProperty("applied").GetInt32().ShouldEqual(3);
}
