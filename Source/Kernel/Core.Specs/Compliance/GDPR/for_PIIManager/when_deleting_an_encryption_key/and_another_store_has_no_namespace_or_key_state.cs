// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Compliance.GDPR.for_PIIManager.when_deleting_an_encryption_key;

public class and_another_store_has_no_namespace_or_key_state : given.a_pii_manager
{
    void Establish()
    {
        var namespaces = Substitute.For<INamespaces>();
        namespaces.GetCanonical(EventStoreNamespace).Returns(Task.FromResult<EventStoreNamespaceName?>(null));
        _namespaceGrains[OtherEventStore] = namespaces;
        _keyStore.HasKeyStateFor(OtherEventStore, EventStoreNamespace, Identifier).Returns(false);
    }

    Task Because() => _manager.DeleteEncryptionKeyFor(Identifier);

    [Fact]
    async Task should_erase_and_confirm_only_the_namespace_that_exists()
    {
        await _keyStore.Received(1).DeleteThroughFor(EventStore, EventStoreNamespace, Identifier, Arg.Any<string>());
        await _keyStore.Received(1).ConfirmErasureFor(EventStore, EventStoreNamespace, Identifier, Arg.Any<string>());
        await _keyStore.DidNotReceive().RecordErasureFor(OtherEventStore, EventStoreNamespace, Identifier, Arg.Any<EncryptionKeyErasureRequest>());
        await _keyStore.DidNotReceive().ConfirmErasureFor(OtherEventStore, EventStoreNamespace, Identifier, Arg.Any<string>());
    }
}
