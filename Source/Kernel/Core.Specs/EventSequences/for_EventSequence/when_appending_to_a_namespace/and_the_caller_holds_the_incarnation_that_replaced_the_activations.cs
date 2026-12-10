// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_to_a_namespace;

/// <summary>
/// The namespace was removed and created again while this activation stayed loaded. Its cached tail and mutation epoch
/// describe the removed namespace, so a concurrency scope decided from them would refuse - or admit - the wrong thing.
/// </summary>
public class and_the_caller_holds_the_incarnation_that_replaced_the_activations : given.a_namespace_bound_sequence
{
    readonly NamespaceIncarnationId _current = new(Guid.NewGuid());
    Exception? _error;

    void Establish()
    {
        var eventStore = Substitute.For<IEventStoreStorage, IHaveNamespaceIncarnations>();
        eventStore.GetNamespace(Arg.Any<EventStoreNamespaceName>()).Returns(_namespaceStorage);
        eventStore.EventTypes.Returns(_eventTypesStorage);
        var marker = Substitute.For<INamespaceMarkerStorage>();
        marker.Get().Returns(new NamespaceMarker(_current, true, 0));
        ((IHaveNamespaceIncarnations)eventStore).GetNamespaceMarker(EventStoreNamespace).Returns(marker);
        _storage.GetEventStore(Arg.Any<EventStoreName>()).Returns(eventStore);
    }

    async Task Because() => _error = await Cratis.Specifications.Catch.Exception(() => _eventSequence.AppendToNamespace(
        _current,
        _events[0],
        _correlationId,
        [],
        Identity.System,
        new ConcurrencyScope(EventSequenceNumber.BeforeFirst, true, null, null, new EventSourceType("Customer"), null)));

    [Fact] void should_ask_for_a_current_activation() => _error.ShouldBeOfExactType<NamespaceIncarnationRequiresReactivation>();
    [Fact] void should_retire_the_activation() => _silo.GrainRuntime.Mock.Invocations.Count(invocation => invocation.Method.Name == nameof(IGrainRuntime.DeactivateOnIdle)).ShouldEqual(1);
    [Fact] void should_not_validate_the_concurrency_scope_against_the_cached_state() => _eventSequenceStorage.DidNotReceiveWithAnyArgs().GetTailSequenceNumber(default, default, default, default, default);
    [Fact] void should_not_validate_constraints() => _constraintValidation.DidNotReceiveWithAnyArgs().Establish(default!, default!, default!);
    [Fact] void should_not_reach_the_fenced_storage() => _fenced.DidNotReceiveWithAnyArgs().Append(default!, default!);
    [Fact] void should_not_use_tokenless_storage() => TokenlessAppendCount.ShouldEqual(0);
}
