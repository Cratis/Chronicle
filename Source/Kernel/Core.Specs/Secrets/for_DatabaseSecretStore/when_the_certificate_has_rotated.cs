// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Secrets.for_DatabaseSecretStore;

public class when_the_certificate_has_rotated : given.a_database_secret_store
{
    string _readAfterRotation;
    string _storedAfterRewrite;
    string _storedBeforeRotation;

    async Task Because()
    {
        await _store.Set(SecretAddress.Global("rotating"), Value);
        _storedBeforeRotation = (await _storage.Get(string.Empty, string.Empty, "rotating")).ProtectedValue;

        var rotatedStorage = Substitute.For<IStorage>();
        var system = Substitute.For<ISystemStorage>();
        system.Secrets.Returns(_storage);
        rotatedStorage.System.Returns(system);
        var rotated = new DatabaseSecretStore(rotatedStorage, EncryptionWith(_previousCertificate, _certificate), TimeProvider.System);

        _readAfterRotation = await rotated.Get(SecretAddress.Global("rotating"));
        await rotated.Set(SecretAddress.Global("rotating"), Value);
        _storedAfterRewrite = (await _storage.Get(string.Empty, string.Empty, "rotating")).ProtectedValue;
    }

    [Fact] void should_have_stored_it_with_the_first_certificate() => _storedBeforeRotation.Contains(_certificate.Thumbprint, StringComparison.Ordinal).ShouldBeTrue();
    [Fact] void should_still_read_what_the_previous_certificate_protected() => _readAfterRotation.ShouldEqual(Value);
    [Fact] void should_protect_a_new_write_with_the_active_certificate() => _storedAfterRewrite.Contains(_previousCertificate.Thumbprint, StringComparison.Ordinal).ShouldBeTrue();
}
