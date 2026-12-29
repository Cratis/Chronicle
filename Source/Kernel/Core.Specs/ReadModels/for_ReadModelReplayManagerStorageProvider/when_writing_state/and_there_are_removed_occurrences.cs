// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_ReadModelReplayManagerStorageProvider.when_writing_state;

[PerFactSpecificationLifecycle]
public class and_there_are_removed_occurrences : given.a_removed_occurrence
{
    Task Because() => _provider.WriteStateAsync("name", GrainId.Create("type", (string)_key), _state);

    [Fact] void should_remove_replayed_occurrence() => _replayedReadModelsStorage.Received(1).Remove(_removedOccurrence);
    [Fact] void should_remove_replayed_read_model_container_from_sink() => _sink.Received(1).Remove(_removedOccurrence.RevertContainerName);
    [Fact]
    void should_remove_read_model_container_before_metadata() =>
        Received.InOrder(() =>
        {
            _sink.Remove(_removedOccurrence.RevertContainerName);
            _replayedReadModelsStorage.Remove(_removedOccurrence);
        });
}
