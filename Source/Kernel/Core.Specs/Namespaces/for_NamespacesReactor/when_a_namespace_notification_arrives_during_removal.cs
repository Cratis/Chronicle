// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Seeding;
using Cratis.Chronicle.Patterns;
using Cratis.Chronicle.Seeding;
using Cratis.Chronicle.Storage.Seeding;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Namespaces.for_NamespacesReactor;

public class when_a_namespace_notification_arrives_during_removal
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_not_seed_a_namespace_when_admission_is_refused_or_lost(bool admittedAtStart)
    {
        var added = new NamespaceAdded("store", "tenant");
        var incarnations = Substitute.For<INamespaceIncarnations>();
        incarnations.IsAdmitted(added.EventStore, added.Namespace).Returns(admittedAtStart);
        var capture = Substitute.For<IPatternCapture>();
        var global = Substitute.For<IResultAwareEventSeeding>();
        var tenant = Substitute.For<IResultAwareEventSeeding>();
        var grains = Substitute.For<IGrainFactory>();
        grains.GetGrain<IResultAwareEventSeeding>(EventSeedingKey.ForGlobal(added.EventStore).ToString()).Returns(global);
        grains.GetGrain<IResultAwareEventSeeding>(EventSeedingKey.ForNamespace(added.EventStore, added.Namespace).ToString()).Returns(tenant);
        global.GetSeededEvents().Returns(Task.FromException<EventSeeds>(new NamespaceClosing(added.Namespace)));
        var reactor = new NamespacesReactor(grains, capture, incarnations, NullLogger<NamespacesReactor>.Instance);

        await reactor.Added(added, null!);

        await capture.Received(admittedAtStart ? 1 : 0).Subscribe(added.EventStore, added.Namespace);
        tenant.ReceivedCalls().ShouldBeEmpty();
    }
}
