// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Federation.for_FederationEnrolledIdentities;

public class when_the_pending_key_cannot_be_unwrapped : given.a_shared_pending_key
{
    given.KeyEncryptionKeyFile _kekFiles;
    FederationEnrolledIdentities _identities;
    FederationPendingKeyLease? _pending;

    async Task Establish()
    {
        _kekFiles = new();
        var kekPath = _kekFiles.Create();
        _identities = new(_registry, given.KeyEncryptionKeyFile.Protection(kekPath, custody: Substitute.For<IEncryptionKeyStorage>()), _grainFactory);
        await _pendingKeys.Stage(_candidate, Operation);
        await _pendingKeys.Complete(_candidate.StagingId, Operation, discard: false);
    }

    void Destroy()
    {
        _pending?.Dispose();
        _identities.Dispose();
        _kekFiles.Dispose();
    }

    async Task Because() => _pending = await _identities.LeasePendingKey(Reason, StagedAt, StagedAt.AddDays(-1), null);

    [Fact] void should_replace_the_key() => _pending!.StagingId.ShouldNotEqual(_candidate.StagingId);
}
