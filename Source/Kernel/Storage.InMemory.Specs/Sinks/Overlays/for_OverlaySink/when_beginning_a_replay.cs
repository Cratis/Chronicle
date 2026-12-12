// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks.Overlays;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink;

public class when_beginning_a_replay : given.an_overlay_over_an_origin
{
    Exception _error;

    async Task Because() => _error = await Catch.Exception(() => _overlay.BeginReplay(new ReplayContext(new ReadModelType("orders", ReadModelGeneration.First), "orders~staging", "orders~staging-revert", DateTimeOffset.UnixEpoch)));

    [Fact] void should_refuse_rather_than_lose_the_copies() => _error.ShouldBeOfExactType<OverlayReplayNotSupported>();
}
