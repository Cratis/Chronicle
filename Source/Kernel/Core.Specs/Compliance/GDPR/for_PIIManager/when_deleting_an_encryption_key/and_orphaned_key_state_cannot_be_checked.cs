// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage.Compliance;
using NSubstitute.ExceptionExtensions;

namespace Cratis.Chronicle.Compliance.GDPR.for_PIIManager.when_deleting_an_encryption_key;

public class and_orphaned_key_state_cannot_be_checked : given.a_pii_manager
{
    Exception _error;

    void Establish()
    {
        var namespaces = Substitute.For<INamespaces>();
        namespaces.GetCanonical(EventStoreNamespace).Returns(Task.FromResult<EventStoreNamespaceName?>(null));
        _namespaceGrains[OtherEventStore] = namespaces;
        _keyStore.HasKeyStateFor(OtherEventStore, EventStoreNamespace, Identifier).ThrowsAsync(new StoreUnreachable());
    }

    async Task Because() => _error = await Catch.Exception(() => _manager.DeleteEncryptionKeyFor(Identifier));

    [Fact]
    async Task should_report_the_failed_probe_without_confirming_erasure()
    {
        _error.ShouldBeOfExactType<EncryptionKeyErasureIncomplete>();
        ((EncryptionKeyErasureIncomplete)_error).Failures.Single().ShouldBeOfExactType<StoreUnreachable>();
        await _keyStore.DidNotReceiveWithAnyArgs().ConfirmErasureFor(default!, default!, default!, default!);
    }
}
