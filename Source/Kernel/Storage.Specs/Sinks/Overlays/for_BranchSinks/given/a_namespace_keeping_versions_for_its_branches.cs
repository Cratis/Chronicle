// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.Sinks.Overlays.for_BranchSinks.given;

/// <summary>
/// A namespace whose sinks keep the version each of its open branches must see, with the orders read model built from
/// the event log and a branch of main that forked before every event.
/// </summary>
public class a_namespace_keeping_versions_for_its_branches : branch_sinks
{
    protected static readonly BranchScope _branchOfMain = BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "what-if");

    protected ISnapshotBranches _snapshots;
    protected IChangeset<AppendedEvent, ExpandoObject> _changeset;

    void Establish()
    {
        _snapshots = Substitute.For<ISnapshotBranches>();
        _snapshots
            .ForkedBefore(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EventSequenceNumber>())
            .Returns([new BranchForkPoint(_branchOfMain, EventSequenceNumber.First, false)]);
        _eventStore.Projections.GetProducersFor(_orders.Identifier, null).Returns([OrdersProjection()]);
        _namespace.Branches.GetOpen().Returns([]);
        _namespace.Sinks.Returns(new SnapshotSinks(_namespaceSinks, "tenant-a", () => _eventStore, _snapshots));

        _changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        _changeset.Changes.Returns([]);
        _changeset.Incoming.Returns(AppendedEvent.EmptyWithEventSequenceNumber(5));
    }

    protected async Task WriteIn(BranchScope scope)
    {
        var sink = await SinksFor(scope).GetFor(_orders);
        await sink.ApplyChanges(new Key("order-1", ArrayIndexers.NoIndexers), _changeset, 5);
    }

    static ProjectionDefinition OrdersProjection() => new(
        ProjectionOwner.Client,
        EventSequenceId.Log,
        "orders-projection",
        _orders.Identifier,
        true,
        true,
        new(),
        new Dictionary<EventType, FromDefinition>(),
        new Dictionary<EventType, JoinDefinition>(),
        new Dictionary<PropertyPath, ChildrenDefinition>(),
        [],
        new(new Dictionary<PropertyPath, string>(), false),
        new Dictionary<EventType, RemovedWithDefinition>(),
        new Dictionary<EventType, RemovedWithJoinDefinition>());
}
