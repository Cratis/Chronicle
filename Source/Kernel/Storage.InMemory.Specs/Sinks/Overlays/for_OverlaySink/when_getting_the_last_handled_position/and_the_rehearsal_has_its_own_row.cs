// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_getting_the_last_handled_position;

public class and_the_rehearsal_has_its_own_row : given.an_overlay_over_an_origin
{
    LastHandledPosition _result;

    async Task Establish() => await _own.ApplyChanges(KeyFor("a"), Changeset(null, Set(null, "status", "shipped")), WrittenAt);

    async Task Because() => _result = await _overlay.GetLastHandledPosition(KeyFor("a"));

    [Fact] public void should_report_the_position_of_its_own_row() => _result.ShouldEqual(LastHandledPosition.At(WrittenAt));
}
