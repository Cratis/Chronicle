// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sinks.Overlays;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink;

public class when_getting_container_presence : given.an_overlay_over_an_origin
{
    ISink _rehearsal;
    ContainerPresence _presence;

    void Establish()
    {
        var suffix = BranchSuffix.For(new RehearsalName("Staging"));
        _rehearsal = Substitute.For<ISink>();
        _rehearsal.GetContainerPresence(new ReadModelContainerName(suffix.Apply("orders-reverted"))).Returns(ContainerPresence.Present);
        _overlay = new(_rehearsal, _origin, _tombstones);
    }

    async Task Because() => _presence = await _overlay.GetContainerPresence("orders-reverted");

    [Fact] void should_answer_for_the_container_of_the_rehearsal() => _presence.ShouldEqual(ContainerPresence.Present);
}
