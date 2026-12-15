// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Encryption.for_EncryptionKeyFence;

public class when_the_namespace_storage_cannot_be_opened : Specification
{
    Exception _failure;

    async Task Because()
    {
        var storage = new EncryptionKeyStorage(Substitute.For<IDatabase>());
        _failure = await Catch.Exception(() => storage.HasKeyStateFor("store", "namespace", "identifier"));
    }

    [Fact] void should_not_infer_absence() => _failure.ShouldBeOfExactType<EncryptionKeyFenceUnavailable>();
}
