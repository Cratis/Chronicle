// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.EventSequences.for_EventSequencesStorageProvider.when_writing_state.given;

public class a_provider_with_fenced_storage : for_EventSequencesStorageProvider.given.an_incarnation_enabled_provider
{
    protected readonly List<NamespaceCommitContext> _contexts = [];
    protected INamespaceFencedEventSequenceStorage _fenced = null!;
    protected INamespaceMarkerStorage _marker = null!;
    protected Exception? _error;

    void Establish()
    {
        eventSequenceStorage = Substitute.For<IEventSequenceStorage, INamespaceFencedEventSequenceStorage>();
        eventStoreNamespaceStorage.GetEventSequence(Arg.Any<EventSequenceId>()).Returns(eventSequenceStorage);
        _fenced = (INamespaceFencedEventSequenceStorage)eventSequenceStorage;
        _fenced.SaveState(Arg.Any<NamespaceCommitContext>(), Arg.Any<EventSequenceState>()).Returns(call =>
        {
            _contexts.Add(call.Arg<NamespaceCommitContext>());
            return Task.CompletedTask;
        });
        _marker = Substitute.For<INamespaceMarkerStorage>();
        capability.GetNamespaceMarker(Arg.Any<EventStoreNamespaceName>()).Returns(_marker);
    }

    protected async Task Write() => _error = await Catch.Exception(() => provider.WriteStateAsync("state", grainId, state));
}
