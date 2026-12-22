// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Branches;
using Cratis.Chronicle.Storage.ReadModels;

namespace Cratis.Chronicle.Storage.Sinks.Overlays.for_OverlaySink.when_matching_a_join;

/// <summary>
/// Production holds the boolean <c language="text">true</c>, which reads the same as the join key
/// <c language="text">True</c>, so only the predicate of the sink the join writes to tells whether it is a match.
/// </summary>
public class in_a_live_rehearsal : Specification
{
    static readonly PropertyPath _active = new("active");
    ISink _own;
    OverlaySink _overlay;

    void Establish()
    {
        var row = new ExpandoObject();
        ((IDictionary<string, object?>)row)["id"] = "a";
        ((IDictionary<string, object?>)row)["active"] = true;
        var origin = Substitute.For<ISink>();
        origin.GetInstances(Arg.Any<ReadModelContainerName?>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<ReadModelInstanceVisibility>())
            .Returns(new ReadModelInstances([row], 1));
        _own = Substitute.For<ISink>();
        _own.FindOrDefault(Arg.Any<Key>()).Returns((ExpandoObject?)null);
        _overlay = new(
            _own,
            origin,
            new OverlayTombstones(Substitute.For<IBranchTombstoneStorage>(), BranchSuffix.For(new RehearsalName("Staging")), "orders"),
            live: true);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_match_an_origin_instance_only_when_the_join_write_would(bool written)
    {
        _own.WouldMatchJoin(_active, "True", Arg.Any<Key>(), Arg.Any<ExpandoObject>()).Returns(written);

        (await _overlay.HasJoinMatch(_active, "True")).ShouldEqual(written);
    }
}
