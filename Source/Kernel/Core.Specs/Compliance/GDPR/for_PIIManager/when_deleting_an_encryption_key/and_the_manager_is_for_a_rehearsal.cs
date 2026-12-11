// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Compliance.GDPR.for_PIIManager.when_deleting_an_encryption_key;

public class and_the_manager_is_for_a_rehearsal : given.a_pii_manager
{
    Exception _error;

    protected override EventStoreNamespaceName ManagerNamespace => BranchScope.ForRehearsal(EventStoreNamespace, "Staging").ScopedNamespace;

    async Task Because() => _error = await Catch.Exception(() => _manager.DeleteEncryptionKeyFor(Identifier));

    [Fact] void should_refuse() => _error.ShouldBeOfExactType<SubjectKeysAreManagedInTheNamespace>();
    [Fact] void should_not_erase_any_key() => _keyStore.DidNotReceive().RecordErasureFor(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>(), Arg.Any<EncryptionKeyErasureRequest>());
}
