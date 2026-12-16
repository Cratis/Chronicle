// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Federation.for_FederationEnrolledIdentities;

public class when_retrying_on_another_silo : given.a_shared_pending_key
{
    given.KeyEncryptionKeyFile _kekFiles;
    FederationEnrolledIdentities _otherSilo;
    byte[] _original;
    FederationPendingKeyLease? _reused;

    async Task Establish()
    {
        _kekFiles = new();
        var path = _kekFiles.Create();
        var custody = Substitute.For<IEncryptionKeyStorage>();
        using var firstSilo = new FederationEnrolledIdentities(_registry, given.KeyEncryptionKeyFile.Protection(path, custody: custody), _grainFactory);
        _otherSilo = new(new given.FakeCertificateRegistry(), given.KeyEncryptionKeyFile.Protection(path, custody: custody), _grainFactory);
        using var firstLease = (await firstSilo.LeasePendingKey(Reason, StagedAt, StagedAt, null))!;
        _original = firstLease.Key.ExportSubjectPublicKeyInfo();
        await firstSilo.CompletePendingKey(firstLease, discard: false);
    }

    void Destroy()
    {
        _reused?.Dispose();
        _otherSilo.Dispose();
        _kekFiles.Dispose();
    }

    async Task Because() => _reused = await _otherSilo.LeasePendingKey(Reason, StagedAt, StagedAt, null);

    [Fact] void should_reuse_the_same_key() => _reused!.Key.ExportSubjectPublicKeyInfo().ShouldEqual(_original);
    [Fact] void should_not_append_a_pending_key_event() => _registry.Appended.ShouldBeEmpty();
}
