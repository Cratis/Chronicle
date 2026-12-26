// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Branches;
using Cratis.Chronicle.Storage.Sinks.Overlays;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_with_a_claim;

/// <summary>
/// The wrappers keep the claim with the sink they actually write to.
/// </summary>
[PerFactSpecificationLifecycle]
public class and_a_wrapper_routes_the_claim : Specification
{
    static readonly Key _key = "row";
    static readonly SinkWriteClaim _claim = new(new("projection", "events"), "partition", 1, null, SinkClaimedWrite.Main);
    readonly IChangeset<AppendedEvent, ExpandoObject> _changes = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();

    /// <summary>Verifies that the sink can write and release only in the overlay container.</summary>
    [Fact]
    public async Task should_write_and_release_only_in_the_overlay_container()
    {
        var own = Substitute.For<ISink>();
        var origin = Substitute.For<ISink>();
        var replay = new OverlayReplay();
        replay.Begin();
        var overlay = new OverlaySink(own, origin, new OverlayTombstones(Substitute.For<IBranchTombstoneStorage>(), BranchSuffix.For(new RehearsalName("Staging")), "orders"), replay: replay);
        own.ApplyChangesWithClaim(_key, _changes, 1, SinkWriteMode.Always, _claim, true).Returns(new SinkClaimResult(SinkWriteResult.Applied([]), SinkClaimOutcome.Stored));
        own.HasClaim(_key, _claim).Returns(true);

        (await overlay.ApplyChangesWithClaim(_key, _changes, 1, SinkWriteMode.Always, _claim, immediately: true)).Outcome.ShouldEqual(SinkClaimOutcome.Stored);
        (await overlay.HasClaim(_key, _claim)).ShouldBeTrue();
        await overlay.ReleaseClaims([_key], [_claim]);

        await own.Received(1).ReleaseClaims(Arg.Is<IReadOnlyCollection<Key>>(keys => keys.Contains(_key)), Arg.Is<IReadOnlyCollection<SinkWriteClaim>>(claims => claims.Contains(_claim)));
        origin.ReceivedCalls().Any(call => call.GetMethodInfo().Name is nameof(ISink.ApplyChangesWithClaim) or nameof(ISink.HasClaim) or nameof(ISink.ReleaseClaims)).ShouldBeFalse();
    }

    /// <summary>Verifies that the sink can return the snapshot inner outcome.</summary>
    [Fact]
    public async Task should_return_the_snapshot_inner_outcome()
    {
        var inner = Substitute.For<ISink>();
        var snapshots = Substitute.For<ISnapshotBranches>();
        snapshots.ForkedBefore("store", "main", 1).Returns(Array.Empty<BranchForkPoint>());
        var snapshot = new SnapshotSink(inner, "store", "main", snapshots, _ => throw new InvalidOperationException("No branch has forked."));
        inner.ApplyChangesWithClaim(_key, _changes, 1, SinkWriteMode.Always, _claim, true).Returns(new SinkClaimResult(SinkWriteResult.Applied([]), SinkClaimOutcome.AlreadyClaimed));

        (await snapshot.ApplyChangesWithClaim(_key, _changes, 1, SinkWriteMode.Always, _claim, immediately: true)).Outcome.ShouldEqual(SinkClaimOutcome.AlreadyClaimed);
    }
}
