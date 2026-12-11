// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Sinks.Overlays;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_reading;

/// <summary>
/// The origin's instance says it was last updated after the fork point of a branch of main, and the branch has no
/// version of its own: the origin changed it after looking for one, so the branch does not see the newer version.
/// </summary>
public class and_the_origin_changed_the_instance_after_the_fork : given.an_overlay_over_an_origin
{
    OverlaySink _branch;
    object? _read;

    async Task Establish()
    {
        _branch = new(_own, _origin, _tombstones, new EventSequenceNumber(SeededAt - 1));
        var initial = await _origin.FindOrDefault(KeyFor("a"));
        await _origin.ApplyChanges(KeyFor("a"), Changeset(initial, Set(initial, WellKnownProperties.LastHandledEventSequenceNumber, SeededAt)), SeededAt);
    }

    async Task Because() => _read = await _branch.FindOrDefault(KeyFor("a"));

    [Fact] void should_not_read_the_newer_version_through() => _read.ShouldBeNull();
}
