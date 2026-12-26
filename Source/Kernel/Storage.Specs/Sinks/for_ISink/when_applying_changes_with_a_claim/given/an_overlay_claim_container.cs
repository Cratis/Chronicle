// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Storage.Branches;
using Cratis.Chronicle.Storage.Sinks.Overlays;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_with_a_claim.given;

internal static class an_overlay_claim_container
{
    internal static OverlaySink Create(ISink own, ISink origin)
    {
        var replay = new OverlayReplay();
        replay.Begin();
        return new OverlaySink(own, origin, new OverlayTombstones(Substitute.For<IBranchTombstoneStorage>(), BranchSuffix.For(new RehearsalName("Staging")), "orders"), replay: replay);
    }
}
