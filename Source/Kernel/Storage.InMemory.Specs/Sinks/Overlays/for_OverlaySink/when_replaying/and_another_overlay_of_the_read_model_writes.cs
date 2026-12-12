// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks.Overlays;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_replaying;

/// <summary>
/// The sinks of a rehearsal hand out a new overlay each time one is asked for, so a replay begun through one is written
/// through others.
/// </summary>
public class and_another_overlay_of_the_read_model_writes : given.a_replay_of_a_live_rehearsal
{
    OverlaySink _other;

    void Establish()
    {
        var replay = new OverlayReplay();
        _overlay = new(_own, _origin, _tombstones, live: true, replay: replay);
        _other = new(_own, _origin, _tombstones, live: true, replay: replay);
    }

    async Task Because()
    {
        await _overlay.BeginReplay(_context);
        await Rebuild(_other, "b", ProductionEvent(2UL, 2UL), Set(null, "status", "rebuilt"));
        await _overlay.EndReplay(_context);
    }

    [Fact] void should_end_the_replay_for_the_other_overlay_too() => _other.IsReplaying.ShouldBeFalse();
    [Fact] void should_write_what_it_rebuilt_to_the_rehearsal() => Row(_own, "b")!["status"].ShouldEqual("rebuilt");
}
