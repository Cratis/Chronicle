// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Secrets;

namespace Cratis.Chronicle.Secrets.for_DatabaseSecretStore;

public class when_a_ciphertext_is_copied_to_another_scope : given.a_database_secret_store
{
    string _read;

    async Task Because()
    {
        await _store.Set(SecretAddress.ForEventStore("orders", "api-key"), Value);
        var original = await _storage.Get("orders", string.Empty, "api-key");
        await _storage.Save(new SecretRecord("billing", string.Empty, "api-key", original.ProtectedValue, original.Modified));
        _read = await _store.Get(SecretAddress.ForEventStore("billing", "api-key"));
    }

    [Fact] void should_not_read_it_as_a_value_of_the_other_scope() => _read.ShouldBeNull();
}
