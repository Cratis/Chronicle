// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_getting_the_last_handled_position;

public class and_there_is_no_row_anywhere : given.an_overlay_over_an_origin
{
    LastHandledPosition _result;

    async Task Because() => _result = await _overlay.GetLastHandledPosition(KeyFor("missing"));

    [Fact] public void should_report_no_row() => _result.ShouldEqual(LastHandledPosition.NoRow);
}
