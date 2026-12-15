// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Namespaces;

namespace Cratis.Chronicle.Compliance.GDPR.for_PIIManager.when_allowing_a_new_encryption_key;

public class and_the_authorized_store_uses_a_different_namespace_spelling : given.a_pii_manager
{
    static readonly EventStoreNamespaceName _copyNamespace = "Some-Namespace";

    void Establish()
    {
        var namespaces = Substitute.For<INamespaces>();
        namespaces.GetCanonical(EventStoreNamespace).Returns(_copyNamespace);
        _namespaceGrains[OtherEventStore] = namespaces;
    }

    Task Because() => _manager.AllowNewEncryptionKeyIn(Identifier, [OtherEventStore]);

    [Fact] Task should_authorize_the_new_lifecycle_using_the_stores_spelling() => _keyStore.Received(1).AuthorizeConfirmedSuccessorFor(OtherEventStore, _copyNamespace, Identifier);
    [Fact] Task should_evict_the_cached_absence_using_the_stores_spelling() => _cacheClient.Received(1).Evict(OtherEventStore, _copyNamespace, Identifier);
}
