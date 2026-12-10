// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequencesStorageProvider.when_writing_state;

public class and_the_activation_has_no_incarnation_and_the_first_incarnation_is_open : given.a_provider_with_fenced_storage
{
    Task Because() => Write();

    [Fact] void should_not_fail() => _error.ShouldBeNull();
    [Fact] void should_adopt_the_open_incarnation() => state.State.ActivationIncarnation.ShouldEqual(incarnation);
    [Fact] void should_save_fenced_with_that_incarnation() => _contexts.Select(_ => _.Incarnation).ShouldContainOnly(incarnation);
    [Fact] void should_not_save_outside_the_fence() => eventSequenceStorage.DidNotReceive().SaveState(Arg.Any<EventSequenceState>());
}
