// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Storage.Compliance.for_EncryptionKeyStorageContract;

public class when_probing_a_store_without_an_existence_probe : Specification
{
    IEncryptionKeyStorage _store;
    Exception _failure;

    void Establish() => _store = new LegacyKeyStorage();

    async Task Because() => _failure = await Catch.Exception(() => _store.HasKeyStateFor("store", "namespace", "identifier"));

    [Fact] void should_refuse_to_infer_absence_from_ordinary_reads() => _failure.ShouldBeOfExactType<EncryptionKeyFenceUnavailable>();

    sealed class LegacyKeyStorage : IEncryptionKeyStorage
    {
        public Task<bool> HasFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, EncryptionKeyRevision? revision = null) =>
            Task.FromResult(false);

        public Task<EncryptionKeyAtRevision?> TryGetLatestFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier) =>
            Task.FromResult<EncryptionKeyAtRevision?>(null);

        public Task<EncryptionKey?> TryGetFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, EncryptionKeyRevision? revision = null) =>
            Task.FromResult<EncryptionKey?>(null);

        public Task<EncryptionKey> GetFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, EncryptionKeyRevision? revision = null) =>
            throw new MissingEncryptionKey(identifier);

        public Task SaveFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, EncryptionKey key, EncryptionKeyRevision? revision = null) =>
            throw new NotSupportedException();

        public Task DeleteFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, EncryptionKeyRevision? revision = null) =>
            throw new NotSupportedException();
    }
}
