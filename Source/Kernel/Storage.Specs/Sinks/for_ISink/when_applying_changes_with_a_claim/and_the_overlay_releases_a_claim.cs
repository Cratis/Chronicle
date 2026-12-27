// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks.Overlays;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_with_a_claim;

/// <summary>
/// Releasing a claim in an overlay leaves the origin untouched.
/// </summary>
public class and_the_overlay_releases_a_claim : Specification
{
    static readonly Key _key = "row";
    static readonly SinkWriteClaim _claim = new(new("projection", "events"), "partition", 1, null, SinkClaimedWrite.Main);
    readonly ISink _own = Substitute.For<ISink>();
    readonly ISink _origin = Substitute.For<ISink>();
    OverlaySink _overlay;

    void Establish() => _overlay = given.an_overlay_claim_container.Create(_own, _origin);

    Task Because() => _overlay.ReleaseClaims([_key], [_claim]);

    /// <summary>Releases the claim from the overlay's own container.</summary>
    /// <returns>Awaitable task.</returns>
    [Fact]
    public Task should_release_the_overlay_claim() =>
        _own.Received(1).ReleaseClaims(Arg.Is<IReadOnlyCollection<Key>>(keys => keys.Contains(_key)), Arg.Is<IReadOnlyCollection<SinkWriteClaim>>(claims => claims.Contains(_claim)));

    /// <summary>Does not release a claim from the origin.</summary>
    [Fact]
    public void should_not_release_a_claim_in_the_origin() => _origin.ReceivedCalls().Any(call => call.GetMethodInfo().Name == nameof(ISink.ReleaseClaims)).ShouldBeFalse();
}
