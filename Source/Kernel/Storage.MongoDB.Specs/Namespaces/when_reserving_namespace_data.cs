// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Storage.MongoDB.Namespaces;

public class when_reserving_namespace_data : Specification
{
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public async Task should_separate_only_when_the_longest_scope_fits(int extraBytes, bool separates)
    {
        var connections = Substitute.For<IMongoDBStorageConnections>();
        var database = new EventStoreDatabase("s", Substitute.For<IMongoDBClientManager>(), Options.Create(new MongoDBOptions()), connections: connections);
        const int longestSuffix = 2 + RehearsalName.MaximumLength + BranchSuffix.BranchLength;
        var name = new EventStoreNamespaceName(new string('a', 63 - "s+es+".Length - "~#1".Length - longestSuffix + extraBytes));
        var inventory = Substitute.For<IEventStoreDatabase>();
        inventory.ComposedCandidate(Arg.Any<EventStoreNamespaceName>()).Returns(call => database.ComposedCandidate(call.Arg<EventStoreNamespaceName>()));
        inventory.GetNamespaceDatabaseInventory(name).Returns(Array.Empty<string>());
        var listing = Substitute.For<INamespaceStorage>();
        listing.GetAll().Returns(Array.Empty<NamespaceState>());
        var reservations = new NamespaceDataReservations(inventory, Substitute.For<INamespaceLifecycleStorage>(), listing);

        var result = await reservations.Reserve(name, 0);

        (result is not null).ShouldEqual(separates);
    }

    [Fact]
    public async Task should_skip_existing_physical_databases_and_legacy_namespace_claims()
    {
        EventStoreNamespaceName name = "orders";
        var database = Substitute.For<IEventStoreDatabase>();
        database.ComposedCandidate(Arg.Any<EventStoreNamespaceName>()).Returns(call => $"store+es+{call.Arg<EventStoreNamespaceName>()}");
        database.GetNamespaceDatabaseInventory(name).Returns(["store+es+ORDERS~#3~qa"]);
        var listing = Substitute.For<INamespaceStorage>();
        listing.GetAll().Returns([new NamespaceState("Orders~#4", DateTimeOffset.UnixEpoch)]);
        var lifecycles = Substitute.For<INamespaceLifecycleStorage>();
        lifecycles.Get("orders~#5").Returns(NamespaceLifecycle.Open("orders~#5", NamespaceIncarnationId.New(), DateTimeOffset.UnixEpoch));

        var result = await new NamespaceDataReservations(database, lifecycles, listing).Reserve(name, 2);

        result.ShouldEqual(new NamespaceDataReservation("orders~#6", 6));
    }
}
