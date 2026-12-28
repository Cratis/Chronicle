// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Compliance.GDPR.for_PIICompliancePropertyValueHandler;

[PerFactSpecificationLifecycle]
public class when_reporting_key_revision_provenance : given.a_property_handler
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_preserve_the_provenance_on_the_original_unwrap_failure(bool recorded)
    {
        var revision = EncryptionKeyRevision.Initial;
        var failure = new EncryptionKeyUnwrapFailed(new CryptographicException());
        _keyStore.TryGetAtRevisionFor(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, Identifier, revision).Returns(new EncryptionKeyAtRevision(_key, revision));
        _encryption.IsEncrypted(Arg.Any<byte[]>()).Returns(true);
        _encryption.TryGetKeyRevision(Arg.Any<byte[]>(), out Arg.Any<EncryptionKeyRevision>()).Returns(call =>
        {
            call[1] = revision;
            return recorded;
        });
        _encryption.Decrypt(Arg.Any<byte[]>(), _key).Returns(_ => throw failure);
        var value = JsonValue.Create(Convert.ToBase64String(new byte[256]));

        var exception = await Catch.Exception(() => _handler.TryRelease(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, Identifier, value));

        exception.ShouldBeSame(failure);
        failure.RevisionWasRecorded.ShouldEqual(recorded);
    }
}
