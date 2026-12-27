// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.ReadModels.for_ReadModelReplayManager.when_recording_a_replay;


public class and_it_left_no_revert_container : given.a_read_model_replay_manager
{
    void Establish() => ContainerIs(0, ContainerPresence.Missing);

    Task Because() => _manager.Replayed("some-observer", ReplayStartedAt(0));

    [Fact] async Task should_not_record_it() => (await _manager.GetOccurrences()).ShouldBeEmpty();
    [Fact] void should_not_store_it() => _stateStorage.State.NewOccurrences.ShouldBeEmpty();
}
