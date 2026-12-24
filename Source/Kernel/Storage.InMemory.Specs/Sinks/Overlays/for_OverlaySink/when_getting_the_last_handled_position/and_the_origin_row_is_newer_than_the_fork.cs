// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_getting_the_last_handled_position;

public class and_the_origin_row_is_newer_than_the_fork : given.an_overlay_over_an_origin
{
    LastHandledPosition _result;

    void Establish()
    {
        var newer = new ExpandoObject();
        ((IDictionary<string, object?>)newer)[WellKnownProperties.LastHandledEventSequenceNumber] = SeededAt;
        var origin = Substitute.For<ISink>();
        origin.FindInPrimaryOrDefault(KeyFor("a")).Returns(newer);
        _overlay = new(_own, origin, _tombstones, forkPoint: WrittenAt);
    }

    async Task Because() => _result = await _overlay.GetLastHandledPosition(KeyFor("a"));

    [Fact] public void should_report_no_row() => _result.ShouldEqual(LastHandledPosition.NoRow);
}
