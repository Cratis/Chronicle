// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_ObserverStateGrainStorageProvider;

public class when_writing_with_a_superseded_writer : given.the_provider
{
    GrainId _grainId;
    IGrainState<ObserverState> _state;
    Exception _error;

    void Establish()
    {
        _grainId = GrainId.Create("type", "key");
        _state = new GrainState<ObserverState> { State = new(), RecordExists = true };
        observerStateStorage.Save(Arg.Any<ObserverState>(), Arg.Any<EventSequenceId>(), Arg.Any<ObserverWriterToken?>())
            .Returns<Task<bool>>(_ => throw new StaleObserverStateWriter("observer", EventSequenceId.Log));
    }

    async Task Because()
    {
        await provider.ReadStateAsync("name", _grainId, _state);
        _error = await Catch.Exception(() => provider.WriteStateAsync("name", _grainId, _state));
    }

    [Fact] void should_propagate_the_refusal() => _error.ShouldBeOfExactType<StaleObserverStateWriter>();
}
