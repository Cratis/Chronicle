// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Storage.Compliance.for_CompositeEncryptionKeyStorage;

public class when_every_store_is_unavailable : Specification
{
    static readonly Exception _temporary = EncryptionKeyFenceUnavailable.Temporarily("subject", new TimeoutException());

    [Fact] Task should_be_temporary_when_every_store_is() => ShouldReport(_temporary, true);
    [Fact] Task should_be_temporary_when_one_store_does_not_respond() => ShouldReport(new EncryptionKeyStoreNotResponding("subject", new TimeoutException()), true);
    [Fact] Task should_not_be_temporary_when_one_fence_is_damaged() => ShouldReport(new EncryptionKeyFenceUnavailable("subject"), false);
    [Fact] Task should_not_be_temporary_when_one_write_outcome_is_unknown() => ShouldReport(new EncryptionKeyFenceWriteOutcomeUnknown("subject", new TimeoutException()), false);
    [Fact] Task should_not_be_temporary_when_one_store_fails_in_another_way() => ShouldReport(new StoreUnreachable(), false);

    static async Task ShouldReport(Exception second, bool temporary)
    {
        CompositeEncryptionKeyStorage composite = new(StoreFailingWith(_temporary), StoreFailingWith(second));
        var latest = await Catch.Exception(() => composite.TryGetLatestFor(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, "subject"));
        var fence = await Catch.Exception(() => composite.GetErasureForRelease(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, "subject"));
        ((EncryptionKeyStorageUnavailable)latest).IsTemporary.ShouldEqual(temporary);
        ((EncryptionKeyFenceUnavailable)fence).IsTemporary.ShouldEqual(temporary);
    }

    static IEncryptionKeyStorage StoreFailingWith(Exception failure)
    {
        var store = Substitute.For<IEncryptionKeyStorage>();
        store.TryGetLatestFor(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>()).Returns(Task.FromException<EncryptionKeyAtRevision?>(failure));
        store.GetErasureForRelease(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>()).Returns(Task.FromException<EncryptionKeyErasure?>(failure));
        return store;
    }
}
