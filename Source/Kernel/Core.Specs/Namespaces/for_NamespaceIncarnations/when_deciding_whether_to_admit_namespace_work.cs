// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnations;

public class when_deciding_whether_to_admit_namespace_work
{
    [Theory]
    [InlineData(null, true)]
    [InlineData(NamespaceLifecycleStatus.Preparing, true)]
    [InlineData(NamespaceLifecycleStatus.Open, true)]
    [InlineData(NamespaceLifecycleStatus.Closing, false)]
    [InlineData(NamespaceLifecycleStatus.Removed, false)]
    [InlineData(NamespaceLifecycleStatus.RecoveryRequired, false)]
    public async Task should_only_allow_work_for_an_admitted_name(NamespaceLifecycleStatus? status, bool expected)
    {
        EventStoreName store = "store";
        EventStoreNamespaceName name = "tenant";
        var lifecycles = Substitute.For<INamespaceLifecycleStorage>();
        lifecycles.Get(name).Returns(status is { } value
            ? NamespaceLifecycle.Open(name, NamespaceIncarnationId.New(), DateTimeOffset.UtcNow) with { Status = value }
            : null);
        var storage = Substitute.For<IStorage>();
        var eventStore = Substitute.For<IEventStoreStorage, IHaveNamespaceIncarnations>();
        storage.GetEventStore(store).Returns(eventStore);
        ((IHaveNamespaceIncarnations)eventStore).NamespaceLifecycles.Returns(lifecycles);
        var routing = new NamespaceIncarnations(storage, Substitute.For<IGrainFactory>(), Options.Create(new ChronicleOptions()));

        (await routing.IsAdmitted(store, name)).ShouldEqual(expected);
    }
}
