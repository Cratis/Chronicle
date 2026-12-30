// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Secrets.for_DatabaseSecretStore;

public class when_setting_a_secret : given.a_database_secret_store
{
    SecretRecordProbe _probe;
    string _read;

    async Task Because()
    {
        await _store.Set(SecretAddress.ForEventStore("orders", "api-key"), Value);
        var stored = await _storage.Get("orders", string.Empty, "api-key");
        _probe = new(stored.ProtectedValue, stored.ToString());
        _read = await _store.Get(SecretAddress.ForEventStore("orders", "api-key"));
    }

    [Fact] void should_not_store_the_value_in_clear_text() => _probe.Stored.ShouldNotContain(Value);
    [Fact] void should_store_it_encrypted_with_the_certificate_ring() => _probe.Stored.StartsWith("crk1:", StringComparison.Ordinal).ShouldBeTrue();
    [Fact] void should_not_put_the_value_in_the_text_of_the_record() => _probe.Text.ShouldNotContain(_probe.Stored);
    [Fact] void should_read_the_value_back_for_the_kernel() => _read.ShouldEqual(Value);

    record SecretRecordProbe(string Stored, string Text);
}
