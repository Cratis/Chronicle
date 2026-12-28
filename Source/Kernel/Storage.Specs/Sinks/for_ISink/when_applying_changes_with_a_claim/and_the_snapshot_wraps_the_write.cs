// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks.Overlays;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_with_a_claim;

/// <summary>
/// The snapshot wrapper preserves the outcome reported by its inner sink.
/// </summary>
public class and_the_snapshot_wraps_the_write : Specification
{
    static readonly Key _key = "row";
    static readonly SinkWriteClaim _claim = new(new("projection", "events"), "partition", 1, null, SinkClaimedWrite.Main);
    readonly IChangeset<AppendedEvent, ExpandoObject> _changes = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
    SnapshotSink _snapshot;
    SinkClaimResult _result;

    void Establish()
    {
        var inner = Substitute.For<ISink>();
        var snapshots = Substitute.For<ISnapshotBranches>();
        snapshots.ForkedBefore("store", "main", 1).Returns(Array.Empty<BranchForkPoint>());
        _snapshot = new SnapshotSink(inner, "store", "main", snapshots, _ => throw new InvalidOperationException("No branch has forked."));
        inner.ApplyChangesWithClaim(_key, _changes, 1, SinkWriteMode.Always, _claim, true).Returns(new SinkClaimResult(SinkWriteResult.Applied([]), SinkClaimOutcome.AlreadyClaimed));
    }

    async Task Because() => _result = await _snapshot.ApplyChangesWithClaim(_key, _changes, 1, SinkWriteMode.Always, _claim, immediately: true);

    /// <summary>Reports that the inner sink already has the claim.</summary>
    [Fact]
    public void should_return_the_snapshot_inner_outcome() => _result.Outcome.ShouldEqual(SinkClaimOutcome.AlreadyClaimed);
}
