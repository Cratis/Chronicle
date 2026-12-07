// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;
using Orleans.TestKit;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_redacting;

/// <summary>
/// An activation that loaded before its namespace existed holds no incarnation to fence its state write on. When the
/// namespace has since been listed but has no lifecycle yet, the owner can open only its first listed identity.
/// </summary>
public class and_the_namespace_was_created_after_the_activation_loaded : given.a_log_whose_state_writes_are_refused_by_the_fence
{
    readonly INamespaceIncarnation _owner = Substitute.For<INamespaceIncarnation>();

    protected override Configuration.Features FeaturesConfiguration => new() { NamespaceIncarnations = true };

    protected override Task<EventSequence> CreateEventSequence()
    {
        var eventStore = Substitute.For<IEventStoreStorage, IHaveNamespaceIncarnations>();
        eventStore.GetNamespace(Arg.Any<EventStoreNamespaceName>()).Returns(_namespaceStorage);
        eventStore.EventTypes.Returns(_eventTypesStorage);
        var lifecycles = Substitute.For<INamespaceLifecycleStorage>();
        lifecycles.Get(Arg.Any<EventStoreNamespaceName>()).Returns(Task.FromResult<NamespaceLifecycle?>(null));
        ((IHaveNamespaceIncarnations)eventStore).NamespaceLifecycles.Returns(lifecycles);
        _storage.GetEventStore(Arg.Any<EventStoreName>()).Returns(eventStore);

        _namespaces.GetCanonical(EventStoreNamespace).Returns(Task.FromResult<EventStoreNamespaceName?>(null));
        return base.CreateEventSequence();
    }

    async Task Because()
    {
        _silo.AddProbe<INamespaceIncarnation>(_ => _owner);
        _namespaces.GetCanonical(EventStoreNamespace).Returns(Task.FromResult<EventStoreNamespaceName?>(EventStoreNamespace));
        await Cratis.Specifications.Catch.Exception(() => _eventSequence.Redact(0UL, RedactionReason.Unknown, CorrelationId.New(), [], Identity.System));
    }

    [Fact] async Task should_request_only_the_listed_identity() => await _owner.Received().TryOpenListedFirstIncarnation(EventStoreNamespace);
}
