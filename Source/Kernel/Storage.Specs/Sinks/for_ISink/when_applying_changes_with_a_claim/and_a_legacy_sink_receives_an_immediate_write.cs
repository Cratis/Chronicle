// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_with_a_claim;

/// <summary>
/// A legacy sink uses its immediate write without storing a claim.
/// </summary>
public class and_a_legacy_sink_receives_an_immediate_write : Specification
{
    static readonly SinkWriteClaim _claim = new(new("projection", "events"), "partition", 1, null, SinkClaimedWrite.Main);
    readonly given.a_legacy_sink_recording_writes _legacy = new();
    readonly IChangeset<AppendedEvent, ExpandoObject> _changes = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
    SinkClaimOutcome _outcome;
    bool _hasClaim;

    async Task Because()
    {
        ISink sink = _legacy;
        _outcome = (await sink.ApplyChangesWithClaim("row", _changes, 1, SinkWriteMode.Always, _claim, immediately: true)).Outcome;
        _hasClaim = await sink.HasClaim("row", _claim);
    }

    /// <summary>Uses the immediate write.</summary>
    [Fact]
    public void should_use_the_immediate_write() => _legacy.Immediate.ShouldBeTrue();

    /// <summary>Does not use the buffered write.</summary>
    [Fact]
    public void should_not_use_the_buffered_write() => _legacy.Buffered.ShouldBeFalse();

    /// <summary>Reports that the write did not store a claim.</summary>
    [Fact]
    public void should_report_the_claim_was_not_stored() => _outcome.ShouldEqual(SinkClaimOutcome.NotStored);

    /// <summary>Does not find a stored claim.</summary>
    [Fact]
    public void should_not_find_a_claim() => _hasClaim.ShouldBeFalse();
}
