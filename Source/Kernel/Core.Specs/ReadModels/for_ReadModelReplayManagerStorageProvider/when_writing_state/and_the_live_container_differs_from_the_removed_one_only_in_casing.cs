// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_ReadModelReplayManagerStorageProvider.when_writing_state;

public class and_the_live_container_differs_from_the_removed_one_only_in_casing : given.a_removed_occurrence
{
    void Establish() =>
        _readModelDefinitionsStorage.GetAll().Returns([Definition(_key.ReadModel, _removedOccurrence.RevertContainerName.Value.ToUpperInvariant())]);

    Task Because() => _provider.WriteStateAsync("name", GrainId.Create("type", (string)_key), _state);

    [Fact] void should_leave_the_live_container_alone() => _sink.DidNotReceive().Remove(_removedOccurrence.RevertContainerName);
}
