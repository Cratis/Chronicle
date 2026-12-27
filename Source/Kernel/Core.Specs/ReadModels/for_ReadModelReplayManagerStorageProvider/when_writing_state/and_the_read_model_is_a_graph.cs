// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Sinks;

namespace Cratis.Chronicle.ReadModels.for_ReadModelReplayManagerStorageProvider.when_writing_state;

public class and_the_read_model_is_a_graph : given.a_removed_occurrence
{
    void Establish()
    {
        var graph = _readModelDefinition with { Sink = new SinkDefinition(SinkConfigurationId.None, WellKnownSinkTypes.Neo4j) };
        _readModelDefinitionsStorage.Get(_key.ReadModel).Returns(graph);
        _readModelDefinitionsStorage.GetAll().Returns([graph]);
    }

    Task Because() => _provider.WriteStateAsync("name", GrainId.Create("type", (string)_key), _state);

    [Fact] void should_not_ask_for_a_sink() => _sinks.DidNotReceiveWithAnyArgs().GetFor(default!);
    [Fact] void should_remove_the_recorded_occurrence() => _replayedReadModelsStorage.Received(1).Remove(_removedOccurrence);
    [Fact] void should_have_nothing_left_to_remove() => _state.State.RemovedOccurrences.ShouldBeEmpty();
}
