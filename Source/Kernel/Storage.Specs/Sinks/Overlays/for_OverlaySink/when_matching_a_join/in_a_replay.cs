// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Branches;

namespace Cratis.Chronicle.Storage.Sinks.Overlays.for_OverlaySink.when_matching_a_join;

/// <summary>
/// A branch replay writes its join to its own container, where only the own sink's exact matcher finds the row: its raw
/// lookup rejects the column, as the SQL sink's lookup rejects a scalar column.
/// </summary>
public class in_a_replay : Specification
{
    static readonly PropertyPath _linkId = new("linkId");
    ISink _own;
    ISink _origin;
    OverlaySink _overlay;
    bool _matched;

    void Establish()
    {
        _own = Substitute.For<ISink>();
        _origin = Substitute.For<ISink>();
        _own.HasJoinMatch(_linkId, "link-1").Returns(true);
        var replay = new OverlayReplay();
        replay.Begin();
        _overlay = new(
            _own,
            _origin,
            new OverlayTombstones(Substitute.For<IBranchTombstoneStorage>(), BranchSuffix.For(new RehearsalName("Staging")), "orders"),
            replay: replay);
    }

    async Task Because() => _matched = await _overlay.HasJoinMatch(_linkId, "link-1");

    [Fact] void should_match_through_the_own_sink_s_exact_matcher() => _matched.ShouldBeTrue();
    [Fact] void should_not_look_in_the_origin() => _origin.ReceivedCalls().ShouldBeEmpty();
}
