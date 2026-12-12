// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Branches;

namespace Cratis.Chronicle.Storage.Sinks.Overlays.for_BranchSinks.given;

public class branch_sinks : Specification
{
    protected static readonly ReadModelDefinition _orders = new(
        "orders",
        "orders",
        "Orders",
        ReadModelOwner.None,
        ReadModelSource.Code,
        ReadModelObserverType.Projection,
        ReadModelObserverIdentifier.Unspecified,
        new SinkDefinition(SinkConfigurationId.None, "df371e5d-b244-48d0-aaad-f298a127dd92"),
        new Dictionary<ReadModelGeneration, JsonSchema>(),
        []);

    protected IEventStoreStorage _eventStore;
    protected ISinks _namespaceSinks;
    protected ISinks _rehearsalSinks;
    protected IEventStoreNamespaceStorage _namespace;
    protected IEventStoreNamespaceStorage _rehearsal;

    void Establish()
    {
        _eventStore = Substitute.For<IEventStoreStorage>();
        _namespaceSinks = Substitute.For<ISinks>();
        _rehearsalSinks = Substitute.For<ISinks>();
        _namespace = Substitute.For<IEventStoreNamespaceStorage>();
        _rehearsal = Substitute.For<IEventStoreNamespaceStorage>();
        _namespace.Sinks.Returns(_namespaceSinks);
        _namespace.BranchTombstones.Returns(Substitute.For<IBranchTombstoneStorage>());
        _rehearsal.Sinks.Returns(_rehearsalSinks);
        _eventStore.GetNamespace((EventStoreNamespaceName)"tenant-a").Returns(_namespace);
        _eventStore.GetNamespace((EventStoreNamespaceName)"tenant-a~staging").Returns(_rehearsal);
        _namespaceSinks.GetFor(Arg.Any<ReadModelDefinition>()).Returns(_ => Substitute.For<ISink>());
        _rehearsalSinks.GetFor(Arg.Any<ReadModelDefinition>()).Returns(_ => Substitute.For<ISink>());
    }

    protected ISinks SinksFor(BranchScope scope) => BranchSinks.For(scope.ScopedNamespace, _ => throw new InvalidOperationException("Not a namespace of the application"), () => _eventStore);
}
