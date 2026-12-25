// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_SnapshotSink;

public class when_getting_the_last_handled_position : given.a_branch_of_main
{
    LastHandledPosition _result;

    async Task Because() => _result = await _snapshot.GetLastHandledPosition(KeyFor("a"));

    [Fact] public void should_report_what_the_inner_sink_holds() => _result.ShouldEqual(LastHandledPosition.At(PlacedAt));
}
