// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_ReadModelReplayManagerStorageProvider.when_writing_state;

public class and_another_read_model_now_lives_in_the_removed_container : given.a_removed_occurrence
{
    void Establish() =>
        _readModelDefinitionsStorage.GetAll().Returns([_readModelDefinition, Definition("AnotherReadModel", _removedOccurrence.RevertContainerName)]);

    Task Because() => _provider.WriteStateAsync("name", GrainId.Create("type", (string)_key), _state);

    [Fact] void should_leave_the_live_container_alone() => _sink.DidNotReceive().Remove(_removedOccurrence.RevertContainerName);
    [Fact] void should_forget_the_occurrence_in_storage() => _replayedReadModelsStorage.Received(1).Remove(_removedOccurrence);
    [Fact] void should_forget_the_occurrence_in_memory() => _state.State!.RemovedOccurrences.ShouldBeEmpty();
}
