// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_ReadModelReplayManager.when_recording_a_replay;


public class and_the_same_container_is_recorded_with_another_time : given.a_read_model_replay_manager
{
    protected override IEnumerable<ReadModelOccurrence> OccurrencesToSeed => [OccurrenceStartedAt(0)];

    Task Because() => _manager.Replayed("some-observer", ReplayStartedAt(0) with { Started = _firstStarted.AddTicks(1) });

    [Fact] async Task should_hold_it_once() => (await _manager.GetOccurrences()).ShouldContainOnly(OccurrenceStartedAt(0));
}
