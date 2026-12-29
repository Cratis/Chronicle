// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks.Overlays;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_with_a_claim;

/// <summary>
/// A claimed write in an overlay belongs to its own container, not the origin.
/// </summary>
public class and_the_overlay_owns_the_write : Specification
{
    static readonly Key _key = "row";
    static readonly SinkWriteClaim _claim = new(new("projection", "events"), "partition", 1, null, SinkClaimedWrite.Main);
    readonly IChangeset<AppendedEvent, ExpandoObject> _changes = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
    readonly ISink _origin = Substitute.For<ISink>();
    OverlaySink _overlay;
    SinkClaimResult _result;

    void Establish()
    {
        var own = Substitute.For<ISink>();
        _overlay = given.an_overlay_claim_container.Create(own, _origin);
        own.ApplyChangesWithClaim(_key, _changes, 1, SinkWriteMode.Always, _claim, true).Returns(new SinkClaimResult(SinkWriteResult.Applied([]), SinkClaimOutcome.Stored));
    }

    async Task Because() => _result = await _overlay.ApplyChangesWithClaim(_key, _changes, 1, SinkWriteMode.Always, _claim, immediately: true);

    /// <summary>Reports the claim stored in the overlay.</summary>
    [Fact]
    public void should_report_the_overlay_claim() => _result.Outcome.ShouldEqual(SinkClaimOutcome.Stored);

    /// <summary>Does not write a claim to the origin.</summary>
    [Fact]
    public void should_not_claim_a_write_in_the_origin() =>
        _origin.ReceivedCalls().Any(call => call.GetMethodInfo().Name == nameof(ISink.ApplyChangesWithClaim)).ShouldBeFalse();
}
