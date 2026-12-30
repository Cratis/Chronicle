// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Secrets.for_DatabaseSecretStore;

public class when_setting_a_value_that_does_not_fit_the_certificate : given.a_database_secret_store
{
    string _jwt;
    string _stored;
    string _read;

    async Task Because()
    {
        _jwt = "eyJhbGciOiJSUzI1NiJ9." + new string('x', 4000) + ".signature";
        await _store.Set(SecretAddress.Global("big-token"), _jwt);
        _stored = (await _storage.Get(string.Empty, string.Empty, "big-token")).ProtectedValue;
        _read = await _store.Get(SecretAddress.Global("big-token"));
    }

    [Fact] void should_store_it_as_an_envelope() => _stored.StartsWith("crk2:", StringComparison.Ordinal).ShouldBeTrue();
    [Fact] void should_read_it_back() => _read.ShouldEqual(_jwt);
}
