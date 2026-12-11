// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.InMemory.Branches;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sinks.Overlays;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_SnapshotSink.given;

/// <summary>
/// Main has the order <c language="text">a</c>, placed at sequence number <see cref="PlacedAt"/>. The branch
/// What-if was started from main right after that, so its fork point is <see cref="ForkPoint"/>, and it has nothing of its
/// own yet. Writes to main go through the <see cref="SnapshotSink"/>.
/// </summary>
public class a_branch_of_main : Specification
{
    protected const ulong PlacedAt = 10UL;
    protected const ulong ForkPoint = 10UL;
    protected static readonly EventStoreName _eventStore = "store";
    protected static readonly EventStoreNamespaceName _namespace = "tenant-a";
    protected static readonly ReadModelContainerName _container = "orders";
    protected static readonly BranchScope _branchScope = BranchScope.ForBranch(_namespace, BranchOrigin.Main, "what-if");
    protected InMemorySink _main;
    protected InMemorySink _branchOwn;
    protected BranchTombstoneStorage _tombstoneStorage;
    protected OverlaySink _branch;
    protected ISnapshotBranches _snapshots;
    protected List<BranchForkPoint> _forkPoints;
    protected Dictionary<BranchScope, OverlaySink> _overlays;
    protected SnapshotSink _snapshot;

    async Task Establish()
    {
        _main = new InMemorySink(ReadModel(), new TypeFormats());
        _branchOwn = new InMemorySink(ReadModel(), new TypeFormats());
        _tombstoneStorage = new();
        _branch = new(_branchOwn, _main, new(_tombstoneStorage, _branchScope.Suffix, _container));
        _forkPoints = [new(_branchScope, ForkPoint, false)];
        _overlays = new() { [_branchScope] = _branch };
        _snapshots = Substitute.For<ISnapshotBranches>();
        _snapshots
            .ForkedBefore(_eventStore, Arg.Any<EventStoreNamespaceName>(), Arg.Any<EventSequenceNumber>())
            .Returns(call => Task.FromResult(new BranchForkPoints(_forkPoints).ForkedBefore(call.ArgAt<EventSequenceNumber>(2))));
        _snapshot = new(_main, _eventStore, _namespace, _snapshots, scope => Task.FromResult(_overlays[scope]));
        await _main.ApplyChanges(KeyFor("a"), Changeset(null, Set(null, "status", "placed")), PlacedAt);
    }

    protected static Key KeyFor(string row) => new(row, ArrayIndexers.NoIndexers);

    protected static IChangeset<AppendedEvent, ExpandoObject> Changeset(ExpandoObject? initial, params Change[] changes)
    {
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.InitialState.Returns(initial ?? new ExpandoObject());
        changeset.Changes.Returns(changes);
        changeset.HasBeenRemoved().Returns(changes.OfType<Removed>().Any());
        return changeset;
    }

    protected static PropertiesChanged<ExpandoObject> Set(ExpandoObject? initial, string property, object? value) =>
        new(initial ?? new ExpandoObject(), [new PropertyDifference(new PropertyPath(property), null, value)]);

    protected static IDictionary<string, object?>? Row(InMemorySink sink, string row) =>
        sink.Collection.TryGetValue(row, out var instance) ? instance : null;

    protected static async Task<string?> StatusIn(ISink sink, string row) =>
        await sink.FindOrDefault(KeyFor(row)) is IDictionary<string, object?> instance ? instance["status"] as string : null;

    protected async Task ChangeMain(string row, string status, ulong at)
    {
        var initial = await _main.FindOrDefault(KeyFor(row));
        await _snapshot.ApplyChanges(KeyFor(row), Changeset(initial, Set(initial, "status", status)), at);
    }

    protected static ReadModelDefinition ReadModel() => new(
        "orders",
        "orders",
        "orders",
        ReadModelOwner.Client,
        ReadModelSource.Code,
        ReadModelObserverType.Projection,
        ReadModelObserverIdentifier.Unspecified,
        SinkDefinition.None,
        new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = new JsonSchema() },
        []);

    void Destroy()
    {
        _main.Dispose();
        _branchOwn.Dispose();
    }
}
