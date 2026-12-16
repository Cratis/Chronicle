// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Federation.for_FederationEnrolledIdentities;

public class when_the_pending_key_cannot_be_unwrapped : Specification
{
    given.FakeCertificateRegistry _registry;
    given.KeyEncryptionKeyFile _kekFiles;
    FederationEnrolledIdentities _identities;
    ECDsa? _pending;

    void Establish()
    {
        _registry = new();
        _kekFiles = new();
        var kekPath = _kekFiles.Create();
        _identities = new(_registry, given.KeyEncryptionKeyFile.Protection(kekPath, custody: Substitute.For<IEncryptionKeyStorage>()));
        _registry.Append("slot", new FederationPendingKeyStaged("enrollment", DateTimeOffset.UtcNow, "staging", Convert.ToBase64String(new byte[64])));
    }

    void Destroy() => _kekFiles.Dispose();

    async Task Because() => _pending = await _identities.GetPendingKey("enrollment", DateTimeOffset.UtcNow.AddDays(-1));

    [Fact] void should_treat_it_as_no_pending_key() => _pending.ShouldBeNull();
    [Fact] void should_have_cleared_it() => _registry.Appended.Select(_ => _.Event).OfType<FederationPendingKeyCleared>().Count().ShouldEqual(1);
}
