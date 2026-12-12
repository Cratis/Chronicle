// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_applying_changes_in_a_live_rehearsal;

/// <summary>
/// The rehearsal's event log reads production's events from before its first own event at the numbers they have in
/// production. Outside a replay they change nothing: the instances the rehearsal took over already hold them.
/// </summary>
public class a_copy_of_production_s_event_from_before_the_rehearsal : given.a_live_rehearsal_over_production
{
    bool _applies;

    async Task Because()
    {
        await Apply("a", RehearsalEvent(3UL, SeededAt), Set(null, "status", "taken-over"));
        _applies = await _overlay.Applies(KeyFor("a"), ProductionEvent(1UL, 1UL));
        await Apply("a", ProductionEvent(1UL, 1UL), Set(null, "status", "placed-again"));
    }

    [Fact] void should_not_apply() => _applies.ShouldBeFalse();
    [Fact] void should_not_change_the_instance_the_rehearsal_took_over() => Row(_own, "a")!["status"].ShouldEqual("taken-over");
}
