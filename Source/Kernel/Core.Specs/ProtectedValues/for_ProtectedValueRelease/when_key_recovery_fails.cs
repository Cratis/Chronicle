// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.ProtectedValues.for_ProtectedValueRelease;

public class when_key_recovery_fails : Specification
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_report_whether_the_release_used_the_recorded_revision(bool recorded)
    {
        var address = (EventStoreName.NotSet, EventStoreNamespaceName.NotSet, (EncryptionKeyIdentifier)"owner");
        var storage = Substitute.For<IEncryptionKeyStorage>();
        var encryption = Substitute.For<IEncryption>();
        var key = new EncryptionKeyAtRevision(new EncryptionKey([1], [2]), EncryptionKeyRevision.Initial);
        storage.TryGetLatestFor(address.Item1, address.Item2, address.Item3).Returns(key);
        storage.TryGetAtRevisionFor(address.Item1, address.Item2, address.Item3, key.Revision).Returns(key);
        encryption.TryGetKeyRevision(Arg.Any<byte[]>(), out Arg.Any<EncryptionKeyRevision>()).Returns(call =>
        {
            call[1] = key.Revision;
            return recorded;
        });
        encryption.Decrypt(Arg.Any<byte[]>(), key.Key).Returns(_ => throw new EncryptionKeyUnwrapFailed(new CryptographicException()));
        var release = new ProtectedValueRelease(storage, encryption, address, []);

        var exception = await Catch.Exception(release.Release);

        ((EncryptionKeyUnrecoverable)exception).RevisionWasRecorded.ShouldEqual(recorded);
    }
}
