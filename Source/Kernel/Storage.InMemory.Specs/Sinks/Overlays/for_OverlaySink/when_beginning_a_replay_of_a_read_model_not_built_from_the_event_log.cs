// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks.Overlays;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink;

/// <summary>
/// Only the event log of a rehearsal or branch holds what it sees of its origin, so a read model built from another event
/// sequence cannot be rebuilt there.
/// </summary>
public class when_beginning_a_replay_of_a_read_model_not_built_from_the_event_log : given.an_overlay_over_an_origin
{
    Exception _error;

    void Establish() => _overlay = new(_own, _origin, _tombstones, isReplayable: () => Task.FromResult(false));

    async Task Because() => _error = await Catch.Exception(() => _overlay.BeginReplay(new ReplayContext(new ReadModelType("orders", ReadModelGeneration.First), "orders", "orders-revert", DateTimeOffset.UnixEpoch)));

    [Fact] void should_refuse() => _error.ShouldBeOfExactType<OverlayReplayNotSupported>();
    [Fact] void should_not_be_replaying() => _overlay.IsReplaying.ShouldBeFalse();
}
