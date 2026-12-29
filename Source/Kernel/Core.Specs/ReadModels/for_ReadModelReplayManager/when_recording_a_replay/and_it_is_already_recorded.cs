// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_ReadModelReplayManager.when_recording_a_replay;

public class and_it_is_already_recorded : given.a_read_model_replay_manager
{
    async Task Because()
    {
        await _manager.Replayed("some-observer", ReplayStartedAt(0));
        await _manager.Replayed("some-observer", ReplayStartedAt(0));
    }

    [Fact] async Task should_hold_it_once() => (await _manager.GetOccurrences()).ShouldContainOnly(OccurrenceStartedAt(0));
    [Fact] void should_write_again() => _storageStats.Writes.ShouldEqual(2);
}
