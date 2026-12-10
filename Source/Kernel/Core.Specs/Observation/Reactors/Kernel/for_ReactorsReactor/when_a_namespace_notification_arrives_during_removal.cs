// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventTypes;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Observation.Reactors.Kernel.for_ReactorsReactor;

public class when_a_namespace_notification_arrives_during_removal
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_complete_delivery_even_if_the_namespace_closes(bool admittedAtStart)
    {
        var added = new NamespaceAdded("store", "tenant");
        var incarnations = Substitute.For<INamespaceIncarnations>();
        incarnations.IsAdmitted(added.EventStore, added.Namespace).Returns(admittedAtStart);
        var reactors = Substitute.For<IReactors>();
        reactors.DiscoverAndRegister(added.EventStore, added.Namespace).Returns(_ => Task.FromException(new NamespaceClosing(added.Namespace)));
        var storage = Substitute.For<IStorage>();
        var store = Substitute.For<IEventStoreStorage>();
        var tenant = Substitute.For<IEventStoreNamespaceStorage>();
        storage.GetEventStore(added.EventStore).Returns(store);
        store.GetNamespace(added.Namespace).Returns(tenant);
        tenant.HasPersistedState().Returns(true);
        var reactor = new ReactorsReactor(reactors, Substitute.For<IEventTypes>(), storage, incarnations, NullLogger<ReactorsReactor>.Instance);

        await reactor.NamespaceAdded(added, null!);

        await reactors.Received(admittedAtStart ? 1 : 0).DiscoverAndRegister(added.EventStore, added.Namespace);
    }
}
