// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.EventSequences.for_EventSequencesStorageProvider.when_writing_state;

public class and_the_namespace_has_no_marker : given.a_provider_with_fenced_storage
{
    void Establish() => _marker.Get().Returns((NamespaceMarker?)null);

    Task Because() => Write();

    [Fact] void should_save_the_state_as_before() => eventSequenceStorage.Received(1).SaveState(state.State);
    [Fact] void should_not_fail() => _error.ShouldBeNull();
}
