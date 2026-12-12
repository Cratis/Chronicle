// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink;

/// <summary>
/// A batch for order <c language="text">a</c> in the rehearsal's event log: production's 9, the rehearsal's first event
/// (watermark 10, production's last change), production's 11. Then the same batch delivered again.
/// </summary>
public class when_choosing_the_events_a_reducer_folds_in_a_live_rehearsal : given.a_live_rehearsal_over_production
{
    AppendedEvent[] _batch;
    IReadOnlyList<AppendedEvent> _folded;
    IReadOnlyList<AppendedEvent> _foldedAgain;

    async Task Because()
    {
        _batch = [ProductionEvent(3UL, 9UL), RehearsalEvent(4UL, SeededAt), ProductionEvent(5UL, 11UL)];
        _folded = await _overlay.EventsToFold(KeyFor("a"), _batch);
        _foldedAgain = await _overlay.EventsToFold(KeyFor("a"), _batch);
    }

    [Fact] void should_leave_out_production_s_events_before_the_rehearsal_takes_the_instance_over() => _folded.ShouldNotContain(_batch[0]);
    [Fact] void should_fold_the_rehearsal_s_event() => _folded.ShouldContain(_batch[1]);
    [Fact] void should_fold_production_s_events_after_the_splice_point() => _folded.ShouldContain(_batch[2]);
    [Fact] void should_take_the_instance_over() => Row(_own, "a").ShouldNotBeNull();
    [Fact] void should_choose_the_same_events_when_delivered_again() => _foldedAgain.ShouldContainOnly(_folded);
}
