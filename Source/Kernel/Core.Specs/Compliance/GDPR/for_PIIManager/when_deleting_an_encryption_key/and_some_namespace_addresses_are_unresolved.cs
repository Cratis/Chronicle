// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage.Compliance;
using NSubstitute.ExceptionExtensions;

namespace Cratis.Chronicle.Compliance.GDPR.for_PIIManager.when_deleting_an_encryption_key;

public class and_some_namespace_addresses_are_unresolved : given.a_pii_manager
{
    static readonly EventStoreName _unavailableStore = "unavailable-store";
    Exception _error;

    void Establish()
    {
        _storage.GetEventStores().Returns([EventStore, OtherEventStore, _unavailableStore]);
        var unknownNamespace = Substitute.For<INamespaces>();
        unknownNamespace.GetCanonical(EventStoreNamespace).Returns(Task.FromResult<EventStoreNamespaceName?>(null));
        _namespaceGrains[OtherEventStore] = unknownNamespace;
        _keyStore.HasKeyStateFor(OtherEventStore, EventStoreNamespace, Identifier).Returns(true);

        var unavailableNamespaces = Substitute.For<INamespaces>();
        unavailableNamespaces.GetCanonical(EventStoreNamespace).ThrowsAsync(new StoreUnreachable());
        _namespaceGrains[_unavailableStore] = unavailableNamespaces;
    }

    async Task Because() => _error = await Catch.Exception(() => _manager.DeleteEncryptionKeyFor(Identifier));

    [Fact]
    void should_fail_for_the_orphaned_key_state_and_the_failed_lookup()
    {
        _error.ShouldBeOfExactType<EncryptionKeyErasureIncomplete>();
        var failures = ((EncryptionKeyErasureIncomplete)_error).Failures;
        failures.Count.ShouldEqual(2);
        failures[0].ShouldBeOfExactType<ErasureNamespaceUnresolved>();
        failures[1].ShouldBeOfExactType<StoreUnreachable>();
    }

    [Fact] Task should_check_for_orphaned_state_only_when_the_lookup_returns_null() => _keyStore.Received(1).HasKeyStateFor(OtherEventStore, EventStoreNamespace, Identifier);
    [Fact] Task should_not_probe_after_a_failed_lookup() => _keyStore.DidNotReceive().HasKeyStateFor(_unavailableStore, EventStoreNamespace, Identifier);
    [Fact] Task should_still_sweep_the_resolved_namespace() => _keyStore.Received(1).DeleteThroughFor(EventStore, EventStoreNamespace, Identifier, Arg.Any<string>());
    [Fact] Task should_not_attempt_to_sweep_an_unresolved_store() => _keyStore.DidNotReceive().DeleteThroughFor(Arg.Is<EventStoreName>(store => store != EventStore), Arg.Any<EventStoreNamespaceName>(), Identifier, Arg.Any<string>());
    [Fact] Task should_not_confirm_an_incomplete_erasure() => _keyStore.DidNotReceiveWithAnyArgs().ConfirmErasureFor(default!, default!, default!, default!);
}
