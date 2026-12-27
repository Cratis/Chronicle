// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias KernelConcepts;

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Compliance.MongoDB;
using KernelEventStoreName = KernelConcepts::Cratis.Chronicle.Concepts.EventStoreName;
using KernelNamespaceName = KernelConcepts::Cratis.Chronicle.Concepts.EventStoreNamespaceName;

namespace Cratis.Chronicle.Integration.Clustering.for_Clustering;

[Collection(ChronicleCollection.Name)]
public class when_recreating_a_namespace_with_encryption_keys_cached_on_both_silos(ClusteringFixture fixture)
{
    [Fact]
    public async Task should_protect_the_same_subject_with_the_recreated_namespaces_stored_key()
    {
        var storeName = $"key-recreate-{Guid.NewGuid():N}"[..25];
        const string name = "cached-tenant";
        const string subject = "same-subject";
        const string replacement = "replacement value";
        var eventStore = (KernelEventStoreName)storeName;
        var namespaceName = (KernelNamespaceName)name;
        var store = await fixture.ChronicleClient.GetEventStore(storeName, name);
        await store.DiscoverAll();
        await store.EventTypes.Register();
        (await store.EventLog.Append(subject, new NamespaceProtectedValueAppended("original value"))).IsSuccess.ShouldBeTrue();

        var first = fixture.SiloServices.GetRequiredService<IEncryptionKeyStorage>();
        var second = fixture.SecondSiloServices.GetRequiredService<IEncryptionKeyStorage>();
        var retired = await first.TryGetLatestFor(eventStore, namespaceName, subject);
        Assert.NotNull(retired);
        var retiredOnSecond = await second.TryGetLatestFor(eventStore, namespaceName, subject);
        Assert.NotNull(retiredOnSecond);
        retiredOnSecond.Key.Fingerprint.ShouldEqual(retired.Key.Fingerprint);

        await store.RemoveNamespace(name);
        store = await fixture.ChronicleClient.GetEventStore(storeName, name);
        (await store.EventLog.Append(subject, new NamespaceProtectedValueAppended(replacement))).IsSuccess.ShouldBeTrue();

        var backing = fixture.SecondSiloServices.GetRequiredService<EncryptionKeyStorage>();
        var persisted = await backing.TryGetLatestFor(eventStore, namespaceName, subject);
        Assert.NotNull(persisted);
        persisted.Key.Fingerprint.ShouldNotEqual(retired.Key.Fingerprint);
        foreach (var cache in new[] { first, second })
        {
            var pair = await cache.TryGetLatestFor(eventStore, namespaceName, subject);
            Assert.NotNull(pair);
            pair.Key.Fingerprint.ShouldEqual(persisted.Key.Fingerprint);
        }

        var events = await store.EventLog.GetFromSequenceNumber(EventSequenceNumber.First);
        ((NamespaceProtectedValueAppended)Assert.Single(events).Content).Value.ShouldEqual(replacement);
    }
}
