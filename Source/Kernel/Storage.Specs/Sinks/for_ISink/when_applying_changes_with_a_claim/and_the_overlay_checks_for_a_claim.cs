// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks.Overlays;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_with_a_claim;

/// <summary>
/// An overlay checks for a claim in its own container, not in its origin.
/// </summary>
public class and_the_overlay_checks_for_a_claim : Specification
{
    static readonly Key _key = "row";
    static readonly SinkWriteClaim _claim = new(new("projection", "events"), "partition", 1, null, SinkClaimedWrite.Main);
    readonly ISink _origin = Substitute.For<ISink>();
    OverlaySink _overlay;
    bool _hasClaim;

    void Establish()
    {
        var own = Substitute.For<ISink>();
        own.HasClaim(_key, _claim).Returns(true);
        _overlay = given.an_overlay_claim_container.Create(own, _origin);
    }

    async Task Because() => _hasClaim = await _overlay.HasClaim(_key, _claim);

    /// <summary>Finds the claim from the overlay's own container.</summary>
    [Fact]
    public void should_find_the_overlay_claim() => _hasClaim.ShouldBeTrue();

    /// <summary>Does not check the origin for a claim.</summary>
    [Fact]
    public void should_not_check_the_origin() => _origin.ReceivedCalls().Any(call => call.GetMethodInfo().Name == nameof(ISink.HasClaim)).ShouldBeFalse();
}
