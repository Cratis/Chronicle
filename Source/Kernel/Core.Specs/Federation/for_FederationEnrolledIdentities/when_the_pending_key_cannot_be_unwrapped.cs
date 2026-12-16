// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Federation.for_FederationEnrolledIdentities;

public class when_the_pending_key_cannot_be_unwrapped : given.a_shared_pending_key
{
    given.KeyEncryptionKeyFile _kekFiles;
    FederationEnrolledIdentities _identities;
    ECDsa? _pending;

    async Task Establish()
    {
        _kekFiles = new();
        var kekPath = _kekFiles.Create();
        _identities = new(_registry, given.KeyEncryptionKeyFile.Protection(kekPath, custody: Substitute.For<IEncryptionKeyStorage>()), _grainFactory);
        await _pendingKeys.Stage(_candidate);
    }

    void Destroy()
    {
        _identities.Dispose();
        _kekFiles.Dispose();
    }

    async Task Because() => _pending = await _identities.GetPendingKey(Reason, StagedAt.AddDays(-1));

    [Fact] void should_treat_it_as_no_pending_key() => _pending.ShouldBeNull();
    [Fact] async Task should_delete_it() => (await _storage.Get()).ShouldBeNull();
}
