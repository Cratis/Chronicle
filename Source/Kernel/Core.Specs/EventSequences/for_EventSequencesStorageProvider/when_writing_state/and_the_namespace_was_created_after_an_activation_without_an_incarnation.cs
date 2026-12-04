// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.EventSequences.for_EventSequencesStorageProvider.when_writing_state;

public class and_the_namespace_was_created_after_an_activation_without_an_incarnation : given.a_provider_with_fenced_storage
{
    void Establish() => _marker.Get().Returns(new NamespaceMarker(new NamespaceIncarnationId(Guid.NewGuid()), true, 0));

    Task Because() => Write();

    [Fact] void should_refuse_the_write() => _error.ShouldBeOfExactType<NamespaceCommitRejected>();
    [Fact] void should_not_save_outside_the_fence() => eventSequenceStorage.DidNotReceive().SaveState(Arg.Any<EventSequenceState>());
    [Fact] void should_not_save_under_a_fence_it_never_held() => _contexts.ShouldBeEmpty();
}
