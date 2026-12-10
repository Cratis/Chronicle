// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias KernelConcepts;

using Cratis.Chronicle.Storage;
using KernelEventStoreName = KernelConcepts::Cratis.Chronicle.Concepts.EventStoreName;
using KernelNamespaceName = KernelConcepts::Cratis.Chronicle.Concepts.EventStoreNamespaceName;

namespace Cratis.Chronicle.Integration.Clustering.for_Clustering;

[Collection(ChronicleCollection.Name)]
public class when_removing_a_namespace_cached_on_every_silo(ClusteringFixture fixture)
{
    [Fact]
    public async Task should_release_the_cached_storage_on_both_silos()
    {
        var storeName = $"cache-release-{Guid.NewGuid():N}"[..25];
        const string name = "cached-tenant";
        var store = await fixture.ChronicleClient.GetEventStore(storeName, name);
        await store.DiscoverAll();
        await store.EventTypes.Register();
        var appended = await store.EventLog.Append("source", new ClusteredEvent(1, ThingId.New(), Priority.High, [], new Address("street", "city", 11111)));
        appended.IsSuccess.ShouldBeTrue();

        var first = fixture.SiloServices.GetRequiredService<IStorage>().GetEventStore((KernelEventStoreName)storeName);
        var second = fixture.SecondSiloServices.GetRequiredService<IStorage>().GetEventStore((KernelEventStoreName)storeName);
        var namespaceName = (KernelNamespaceName)name;
        var cachedOnFirst = first.GetNamespace(namespaceName);
        var cachedOnSecond = second.GetNamespace(namespaceName);
        Assert.NotSame(cachedOnFirst, cachedOnSecond);

        await store.RemoveNamespace(name);

        Assert.NotSame(cachedOnFirst, first.GetNamespace(namespaceName));
        Assert.NotSame(cachedOnSecond, second.GetNamespace(namespaceName));
    }
}
