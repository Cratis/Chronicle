// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Federation.for_FederationCertificateRegistry;

public class when_staging_and_clearing_the_pending_key : given.a_federation_registry
{
    given.KeyEncryptionKeyFile _kekFiles;
    string? _firstPublicKey;
    string? _secondPublicKey;
    FederationPendingKeyStaged? _afterClearing;

    void Establish() => _kekFiles = new();

    void Destroy() => _kekFiles.Dispose();

    async Task Because()
    {
        var keyPath = _kekFiles.Create();
        var now = DateTimeOffset.UtcNow;
        var notBefore = now.AddMinutes(-1);
        using var firstRegistry = CreateCertificateRegistry();
        using var first = new FederationEnrolledIdentities(firstRegistry, given.KeyEncryptionKeyFile.Protection(keyPath, custody: Substitute.For<IEncryptionKeyStorage>()));
        var staged = (await first.StagePendingKey("enrollment", now, notBefore, null))!.Value;
        using (staged.Key)
        {
            _firstPublicKey = staged.Key.ExportSubjectPublicKeyInfoPem();
        }

        using var secondRegistry = CreateCertificateRegistry();
        using var second = new FederationEnrolledIdentities(secondRegistry, given.KeyEncryptionKeyFile.Protection(keyPath, custody: Substitute.For<IEncryptionKeyStorage>()));
        var reused = (await second.GetPendingKey("enrollment", notBefore, null))!.Value;
        using (reused.Key)
        {
            _secondPublicKey = reused.Key.ExportSubjectPublicKeyInfoPem();
        }

        await second.ClearPendingKey(reused.StagingId!);
        _afterClearing = await firstRegistry.GetPendingKey();
    }

    [Fact] void should_reuse_the_key_on_a_fresh_silo() => _secondPublicKey.ShouldEqual(_firstPublicKey);
    [Fact] void should_clear_the_key_across_silos() => _afterClearing.ShouldBeNull();
}
