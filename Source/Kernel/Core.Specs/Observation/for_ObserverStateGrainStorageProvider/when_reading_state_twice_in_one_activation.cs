// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_ObserverStateGrainStorageProvider;

public class when_reading_state_twice_in_one_activation : given.the_provider
{
    GrainId _grainId;
    IGrainState<ObserverState> _state;
    ObserverWriterToken _claimed;

    void Establish()
    {
        _grainId = GrainId.Create("type", "key");
        _state = new GrainState<ObserverState> { State = new(), RecordExists = true };
        _claimed = ObserverWriterToken.New();
        observerStateStorage.ClaimWriter(Arg.Any<ObserverId>(), Arg.Any<EventSequenceId>()).Returns(_claimed);
    }

    async Task Because()
    {
        await provider.ReadStateAsync("name", _grainId, _state);
        await provider.ReadStateAsync("name", _grainId, _state);
        await provider.WriteStateAsync("name", _grainId, _state);
    }

    [Fact] void should_claim_a_writer_once() => observerStateStorage.Received(1).ClaimWriter(Arg.Any<ObserverId>(), Arg.Any<EventSequenceId>());
    [Fact] void should_write_under_the_claimed_writer() => observerStateStorage.Received(1).Save(Arg.Any<ObserverState>(), Arg.Any<EventSequenceId>(), _claimed);
}
