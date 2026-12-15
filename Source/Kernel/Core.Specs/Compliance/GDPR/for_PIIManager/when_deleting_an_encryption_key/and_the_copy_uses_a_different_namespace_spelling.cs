// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Chronicle.Storage.Events.Constraints;

namespace Cratis.Chronicle.Compliance.GDPR.for_PIIManager.when_deleting_an_encryption_key;

public class and_the_copy_uses_a_different_namespace_spelling : given.a_pii_manager
{
    const string PendingRequestId = "pending-copy-erasure";
    static readonly EventStoreNamespaceName _copyNamespace = "Some-Namespace";
    IUniqueConstraintsStorage _claims;

    void Establish()
    {
        var namespaces = Substitute.For<INamespaces>();
        namespaces.GetCanonical(EventStoreNamespace).Returns(_copyNamespace);
        _namespaceGrains[OtherEventStore] = namespaces;

        _keyStore.GetFenceFor(OtherEventStore, _copyNamespace, Identifier)
            .Returns(new EncryptionKeyErasure(EncryptionKeyRevision.Initial, [Key.Fingerprint], NewKeyAllowed: false, Requests: [new(PendingRequestId)]));

        var namespaceStorage = Substitute.For<IEventStoreNamespaceStorage>();
        _claims = Substitute.For<IUniqueConstraintsStorage>();
        _storage.GetEventStore(OtherEventStore).GetNamespace(_copyNamespace).Returns(namespaceStorage);
        namespaceStorage.GetEventSequences().Returns([EventSequenceId.Log]);
        namespaceStorage.GetUniqueConstraintsStorage(EventSequenceId.Log).Returns(_claims);
    }

    Task Because() => _manager.DeleteEncryptionKeyFor(Identifier);

    [Fact] Task should_resume_the_pending_request_at_the_copy() => _keyStore.Received(1).RecordErasureFor(OtherEventStore, _copyNamespace, Identifier, new EncryptionKeyErasureRequest(PendingRequestId));
    [Fact] Task should_sweep_the_copy_using_the_pending_request() => _keyStore.Received(1).DeleteThroughFor(OtherEventStore, _copyNamespace, Identifier, PendingRequestId);
    [Fact] Task should_not_sweep_using_the_origin_spelling() => _keyStore.DidNotReceive().DeleteThroughFor(OtherEventStore, EventStoreNamespace, Identifier, Arg.Any<string>());
    [Fact] Task should_remove_the_subjects_unique_claims_at_the_copy() => _claims.Received(1).RemoveForSubject(new Subject(Identifier.Value), Arg.Any<CancellationToken>());
    [Fact] Task should_evict_the_copy() => _cacheClient.Received(1).Evict(OtherEventStore, _copyNamespace, Identifier);
    [Fact] Task should_confirm_the_request_at_the_copy() => _keyStore.Received(1).ConfirmErasureFor(OtherEventStore, _copyNamespace, Identifier, PendingRequestId);
}
