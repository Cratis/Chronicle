// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Compliance;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.ProtectedValues.for_ProtectedValueRelease;

public class when_the_key_read_fails_while_releasing_leniently : given.a_rotated_key
{
    void Establish() => _storage.TryGetAtRevisionFor(Address.Item1, Address.Item2, Address.Item3, Arg.Any<EncryptionKeyRevision>())
        .Returns<EncryptionKeyAtRevision?>(_ => throw new TaskCanceledException());

    async Task Because() => _failure = await Catch.Exception(() => new ProtectedValueRelease(_storage, _encryption, Address, _encrypted).ReleaseOrEmpty());

    [Fact] void should_fail_rather_than_release_an_empty_value() => _failure.ShouldBeOfExactType<EncryptionKeyStorageUnavailable>();
}
