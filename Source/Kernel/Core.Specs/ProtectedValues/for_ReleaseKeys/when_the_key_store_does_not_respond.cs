// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.ProtectedValues.for_ReleaseKeys;

public class when_the_key_store_does_not_respond : Specification
{
    static readonly EncryptionKeyIdentifier _subject = "subject";
    readonly TimeoutException _cause = new();
    IEncryptionKeyStorage _storage;
    Exception _keyReadFailure;
    Exception _fenceReadFailure;

    void Establish()
    {
        _storage = Substitute.For<IEncryptionKeyStorage>();
        _storage.TryGetLatestFor(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, _subject)
            .Returns(Task.FromException<EncryptionKeyAtRevision?>(new EncryptionKeyStoreNotResponding(_subject, _cause)));
    }

    async Task Because()
    {
        _keyReadFailure = await Catch.Exception(() => new ProtectedValueRelease(_storage, Substitute.For<IEncryption>(), (EventStoreName.NotSet, EventStoreNamespaceName.NotSet, _subject), []).ReleaseOrEmpty());

        _storage.GetErasureForRelease(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, _subject)
            .Returns(Task.FromException<EncryptionKeyErasure?>(new EncryptionKeyStoreNotResponding(_subject, _cause)));
        _fenceReadFailure = await Catch.Exception(() => ReleaseKeys.GetErasureForRelease(_storage, EventStoreName.NotSet, EventStoreNamespaceName.NotSet, _subject));
    }

    [Fact] void should_not_release_an_empty_value_when_the_key_cannot_be_read() => _keyReadFailure.ShouldBeOfExactType<EncryptionKeyStoreNotResponding>();
    [Fact] void should_report_a_temporarily_unavailable_fence_when_the_fence_cannot_be_read() => (_fenceReadFailure is EncryptionKeyFenceUnavailable { IsTemporary: true }).ShouldBeTrue();
    [Fact] void should_keep_the_actual_cause_of_the_unavailable_fence() => _fenceReadFailure.InnerException.ShouldEqual(_cause);
}
