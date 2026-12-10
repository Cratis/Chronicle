// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.EventSequences.for_EventSequencesStorageProvider.when_writing_state;

public class and_the_namespace_was_created_again_since_activation : given.a_provider_with_fenced_storage
{
    void Establish()
    {
        state.State.ActivationIncarnation = incarnation;
        _fenced.SaveState(Arg.Any<NamespaceCommitContext>(), Arg.Any<EventSequenceState>()).Returns(Task.FromException(new NamespaceCommitRejected(NamespaceCommitRejectionReason.IncarnationMismatch)));
    }

    Task Because() => Write();

    [Fact] void should_refuse_the_write() => _error.ShouldBeOfExactType<NamespaceCommitRejected>();
    [Fact] void should_not_save_outside_the_fence() => eventSequenceStorage.DidNotReceive().SaveState(Arg.Any<EventSequenceState>());
}
