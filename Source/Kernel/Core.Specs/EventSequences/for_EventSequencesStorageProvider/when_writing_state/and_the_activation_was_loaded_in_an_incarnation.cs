// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequencesStorageProvider.when_writing_state;

public class and_the_activation_was_loaded_in_an_incarnation : given.a_provider_with_fenced_storage
{
    void Establish() => state.State.ActivationIncarnation = incarnation;

    Task Because() => Write();

    [Fact] void should_save_under_the_fence_of_the_incarnation_the_state_was_loaded_in() => _contexts.Single().Incarnation.ShouldEqual(incarnation);
    [Fact] void should_not_save_outside_the_fence() => eventSequenceStorage.DidNotReceive().SaveState(Arg.Any<EventSequenceState>());
}
